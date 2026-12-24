// Mẫu đã chạy thử ngày 24/12/2026 với FFmpeg 6.1.1 trên Ubuntu 24.04. Đích: backend/XuongKenh.Api/Services/Render/FfmpegArgs.cs
using System.Globalization;

namespace XuongKenh.Api.Services.Render;

public enum ClipFit { Cover, Blur }

/// <param name="Path">Tệp đã nằm trong kho, không phải địa chỉ web.</param>
/// <param name="FocusX">Vị trí giữ lại khi cắt cảnh ngang thành dọc, 0 là mép trái, 1 là mép phải.</param>
public record ClipInput(string Path, bool IsImage, int InMs, int Frames, ClipFit Fit, double FocusX);

/// <summary>
/// Dựng danh sách tham số cho FFmpeg. Luôn đưa vào ProcessStartInfo.ArgumentList, không ghép thành một chuỗi lệnh,
/// để tên tệp và chữ của người dùng không bao giờ thành lệnh.
/// </summary>
public static class FfmpegArgs
{
    private const string Head = "-hide_banner -nostdin -y -loglevel error -progress pipe:1";
    // Tệp do người dùng đưa vào chỉ được đọc từ đĩa, để một danh sách phát giả dạng video không kéo địa chỉ web về.
    private static readonly string[] LocalOnly = ["-protocol_whitelist", "file,pipe"];
    private const string VideoOut = "-c:v libx264 -preset veryfast -crf 18 -pix_fmt yuv420p -video_track_timescale 15360 -an";

    /// <summary>Đưa mọi giọng đọc về cùng dạng: WAV 48 kHz một kênh, cắt khoảng lặng hai đầu, âm lượng đều.</summary>
    public static List<string> NormalizeVoice(string input, string output) =>
    [
        .. Head.Split(' '), .. LocalOnly, "-i", input, "-vn",
        "-af", "silenceremove=start_periods=1:start_threshold=-45dB:start_silence=0.05,areverse,"
             + "silenceremove=start_periods=1:start_threshold=-45dB:start_silence=0.08,areverse,"
             + "loudnorm=I=-16:TP=-1.5:LRA=11",
        "-ar", "48000", "-ac", "1", "-c:a", "pcm_s16le", output,
    ];

    /// <summary>Một cảnh thành một đoạn MP4 không tiếng, đúng số khung hình. Clip ngắn thì giữ khung cuối.</summary>
    public static List<string> Segment(IReadOnlyList<ClipInput> clips, string output)
    {
        List<string> args = [.. Head.Split(' ')];
        List<string> filters = [];
        for (var i = 0; i < clips.Count; i++)
        {
            var clip = clips[i];
            if (!clip.IsImage) args.AddRange(["-ss", Seconds(clip.InMs)]);
            args.AddRange([.. LocalOnly, "-i", clip.Path]);

            var x = Math.Clamp(clip.FocusX, 0, 1).ToString("0.###", CultureInfo.InvariantCulture);
            var frames = clip.Frames.ToString(CultureInfo.InvariantCulture);
            var size = clip.IsImage ? "2160:3840" : "1080:1920";
            var (w, h) = clip.IsImage ? (2160, 3840) : (1080, 1920);
            var cover = $"scale={size}:force_original_aspect_ratio=increase,crop={size}:(iw-{w})*{x}:(ih-{h})/2";

            // Ảnh: phóng chậm 8%. Phim: đủ khung thì thôi, thiếu thì giữ khung cuối.
            var time = clip.IsImage
                ? $"zoompan=z='1+0.08*on/{frames}':x='iw/2-(iw/zoom/2)':y='ih/2-(ih/zoom/2)':d={frames}:s=1080x1920:fps=30"
                : $"fps=30,tpad=stop_mode=clone:stop=-1,trim=end_frame={frames}";
            var end = $"{time},trim=end_frame={frames},setpts=N/30/TB,setsar=1,format=yuv420p[c{i}]";

            filters.Add(clip.Fit == ClipFit.Cover
                ? $"[{i}:v]{cover},{end}"
                : $"[{i}:v]split[a{i}][b{i}];[a{i}]{cover},gblur=sigma=40,eq=brightness=-0.12[bg{i}];"
                  + $"[b{i}]scale={size}:force_original_aspect_ratio=decrease[fg{i}];"
                  + $"[bg{i}][fg{i}]overlay=(W-w)/2:(H-h)/2,{end}");
        }
        filters.Add(string.Concat(Enumerable.Range(0, clips.Count).Select(i => $"[c{i}]")) + $"concat=n={clips.Count}:v=1:a=0[v]");
        args.AddRange(["-filter_complex", string.Join(';', filters), "-map", "[v]", "-frames:v",
            clips.Sum(c => c.Frames).ToString(CultureInfo.InvariantCulture), .. VideoOut.Split(' '), output]);
        return args;
    }

    /// <summary>
    /// Nối các cảnh, ghi chữ, trộn giọng với nhạc nền rồi xuất tệp đăng được.
    /// Chạy với thư mục làm việc là thư mục tạm của lần dựng, vì bộ lọc ass và fontsdir dùng đường dẫn tương đối.
    /// </summary>
    /// <param name="listFile">Tệp danh sách của concat demuxer, mỗi dòng: file 's0.mp4'.</param>
    /// <param name="voices">Giọng từng cảnh, null là cảnh không lời.</param>
    /// <param name="frames">Số khung hình từng cảnh, cùng thứ tự với voices.</param>
    public static List<string> Final(string listFile, IReadOnlyList<string?> voices, IReadOnlyList<int> frames,
        string assFile, string? music, double musicDb, bool draft, string output)
    {
        List<string> args = [.. Head.Split(' '), "-f", "concat", "-safe", "0", "-i", listFile];
        List<string> filters = [];
        var input = 1;
        for (var i = 0; i < voices.Count; i++)
        {
            var length = $"atrim=duration={Seconds(Subtitles.ToMs(frames[i]))},asetpts=N/SR/TB[a{i}]";
            if (voices[i] is { } voice)
            {
                args.AddRange(["-i", voice]);
                filters.Add($"[{input++}:a]aformat=sample_rates=48000:channel_layouts=mono,apad,{length}");
            }
            else
            {
                filters.Add($"anullsrc=r=48000:cl=mono,{length}");
            }
        }
        filters.Add(string.Concat(Enumerable.Range(0, voices.Count).Select(i => $"[a{i}]")) + $"concat=n={voices.Count}:v=0:a=1[voice]");

        var mix = "[voice]";
        if (music is not null)
        {
            args.AddRange(["-stream_loop", "-1", "-i", music]);
            var db = musicDb.ToString("0.#", CultureInfo.InvariantCulture);
            // Có tiếng nói thì nhạc tự nhỏ lại.
            filters.Add("[voice]asplit[v1][v2]");
            filters.Add($"[{input}:a]aformat=sample_rates=48000:channel_layouts=mono,volume={db}dB[m]");
            filters.Add("[m][v1]sidechaincompress=threshold=0.03:ratio=8:attack=20:release=400[duck]");
            filters.Add("[v2][duck]amix=inputs=2:duration=first:normalize=0[mixed]");
            mix = "[mixed]";
        }
        filters.Add($"{mix}loudnorm=I=-14:TP=-1.5:LRA=11,aresample=48000[aout]");
        filters.Add($"[0:v]ass={assFile}:fontsdir=fonts{(draft ? ",scale=540:960" : "")}[vout]");

        args.AddRange(["-filter_complex", string.Join(';', filters), "-map", "[vout]", "-map", "[aout]",
            "-c:v", "libx264", "-preset", draft ? "ultrafast" : "medium", "-crf", draft ? "30" : "20",
            "-pix_fmt", "yuv420p", "-r", "30", "-c:a", "aac", "-b:a", "160k", "-ac", "2",
            "-frames:v", frames.Sum().ToString(CultureInfo.InvariantCulture), "-shortest", "-movflags", "+faststart", output]);
        return args;
    }

    private static string Seconds(int ms) => (ms / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
}
