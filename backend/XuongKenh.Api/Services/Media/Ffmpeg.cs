using System.Diagnostics;
using System.Text;
using System.Text.Json;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Media;

/// <summary>Câu báo lỗi người dùng đọc hiểu được. Chi tiết kỹ thuật nằm trong log.</summary>
public class MediaException(string message) : Exception(message);

public record ProbeResult(MediaKind? Kind, int? Width, int? Height, int? DurationMs);

/// <summary>Chạy ffmpeg, ffprobe bằng ArgumentList. Hủy thì giết cả cây tiến trình.</summary>
public static class Ffmpeg
{
    public static async Task<ProbeResult> ProbeAsync(string path, CancellationToken ct)
    {
        // -protocol_whitelist file,pipe: tệp danh sách phát (HLS...) không kéo địa chỉ khác về được.
        var (exitCode, stdout, _) = await RunProcessAsync("ffprobe",
            ["-v", "quiet", "-protocol_whitelist", "file,pipe", "-print_format", "json", "-show_format", "-show_streams", path], ct);
        if (exitCode != 0 || string.IsNullOrWhiteSpace(stdout))
            throw new MediaException("Không đọc được tệp, có thể tệp đã hỏng hoặc sai định dạng");
        return Parse(stdout);
    }

    /// <param name="onFrame">Đọc được từ dòng "frame=" của "-progress pipe:1", gọi mỗi khi FFmpeg báo tiến độ mới.</param>
    /// <param name="workingDirectory">Bộ lọc ass và fontsdir của FfmpegArgs.Final dùng đường dẫn tương đối, cần chạy đúng thư mục.</param>
    public static async Task RunAsync(IReadOnlyList<string> args, CancellationToken ct, Action<int>? onFrame = null, string? workingDirectory = null)
    {
        var (exitCode, _, stderr) = await RunProcessAsync("ffmpeg", args, ct, onFrame, workingDirectory);
        if (exitCode != 0) throw new MediaException($"FFmpeg không dựng được tệp này: {Clip(stderr)}");
    }

    public record RenderCheck(int Width, int Height, int Frames, int? AudioSampleRate);

    /// <summary>Kiểm tra tệp vừa dựng bằng -count_frames: nb_frames trong metadata không đáng tin với mọi container.</summary>
    public static async Task<RenderCheck> ProbeRenderAsync(string path, CancellationToken ct)
    {
        var (exitCode, stdout, _) = await RunProcessAsync("ffprobe",
            ["-v", "quiet", "-protocol_whitelist", "file,pipe", "-count_frames", "-print_format", "json", "-show_streams", path], ct);
        if (exitCode != 0 || string.IsNullOrWhiteSpace(stdout))
            throw new MediaException("Không đọc lại được tệp vừa dựng");

        using var doc = JsonDocument.Parse(stdout);
        List<JsonElement> streams = doc.RootElement.TryGetProperty("streams", out var s) ? [.. s.EnumerateArray()] : [];
        var video = streams.FirstOrDefault(x => x.GetProperty("codec_type").GetString() == "video");
        if (video.ValueKind == JsonValueKind.Undefined) throw new MediaException("Tệp vừa dựng không có hình");
        var audio = streams.FirstOrDefault(x => x.GetProperty("codec_type").GetString() == "audio");

        return new RenderCheck(
            video.GetProperty("width").GetInt32(),
            video.GetProperty("height").GetInt32(),
            int.Parse(video.GetProperty("nb_read_frames").GetString()!),
            audio.ValueKind != JsonValueKind.Undefined && audio.TryGetProperty("sample_rate", out var sr) ? int.Parse(sr.GetString()!) : null);
    }

    private static string Clip(string s) => s.Length > 300 ? s[..300] : s;

    private static ProbeResult Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var format = root.GetProperty("format");
        var formatName = format.TryGetProperty("format_name", out var fn) ? fn.GetString() ?? "" : "";
        var tokens = formatName.Split(',');
        List<JsonElement> streams = root.TryGetProperty("streams", out var s) ? [.. s.EnumerateArray()] : [];
        var video = streams.FirstOrDefault(x => x.GetProperty("codec_type").GetString() == "video");
        var hasAudio = streams.Any(x => x.GetProperty("codec_type").GetString() == "audio");
        var isImage = tokens.Any(x => x is "image2" or "png_pipe" or "jpeg_pipe" or "webp_pipe" or "gif");

        MediaKind? kind = isImage ? MediaKind.Image
            : video.ValueKind != JsonValueKind.Undefined ? MediaKind.Video
            : hasAudio ? MediaKind.Audio
            : null;
        int? width = video.ValueKind != JsonValueKind.Undefined && video.TryGetProperty("width", out var w) ? w.GetInt32() : null;
        int? height = video.ValueKind != JsonValueKind.Undefined && video.TryGetProperty("height", out var h) ? h.GetInt32() : null;
        int? durationMs = format.TryGetProperty("duration", out var d) && double.TryParse(d.GetString(), out var seconds)
            ? (int)(seconds * 1000)
            : null;

        return new ProbeResult(kind, width, height, isImage ? null : durationMs);
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)> RunProcessAsync(
        string exe, IReadOnlyList<string> args, CancellationToken ct, Action<int>? onFrame = null, string? workingDirectory = null)
    {
        var info = new ProcessStartInfo(exe) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        if (workingDirectory is not null) info.WorkingDirectory = workingDirectory;
        foreach (var a in args) info.ArgumentList.Add(a);

        Process process;
        try
        {
            process = Process.Start(info) ?? throw new MediaException("Máy chưa có FFmpeg");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new MediaException("Máy chưa có FFmpeg");
        }

        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            stdout.AppendLine(e.Data);
            if (onFrame is not null && e.Data.StartsWith("frame=", StringComparison.Ordinal)
                && int.TryParse(e.Data["frame=".Length..], out var frame))
                onFrame(frame);
        };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) stderr.AppendLine(e.Data); };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        await using var registration = ct.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { /* đã thoát */ }
        });
        await process.WaitForExitAsync(ct);
        return (process.ExitCode, stdout.ToString(), stderr.ToString());
    }
}
