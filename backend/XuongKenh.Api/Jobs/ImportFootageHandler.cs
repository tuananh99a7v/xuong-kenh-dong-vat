using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Media;

namespace XuongKenh.Api.Jobs;

public record ImportFootagePayload(Guid MediaId, string DownloadUrl);

/// <summary>Tải cảnh từ kho ngoài về rồi đi tiếp như tệp thường: xếp việc ProcessMedia làm bản xem nhanh
/// và ảnh nhỏ, giống hệt luồng của /api/media.</summary>
public class ImportFootageHandler(AppDbContext db, IMediaStore store, JobQueue queue, IHttpClientFactory httpClientFactory) : IJobHandler
{
    public static string Type => "ImportFootage";
    public static int MaxAttempts => 3;

    private const long MaxBytes = 500L * 1024 * 1024;

    public async Task<object?> RunAsync(JobContext job, CancellationToken ct)
    {
        var payload = job.Payload<ImportFootagePayload>();
        var media = await db.MediaAssets.FirstOrDefaultAsync(x => x.Id == payload.MediaId, ct);
        if (media is null) return null;

        job.Report(10, "Đang tải cảnh về");
        var tempPath = Path.Combine(store.TempDirectory, $"{media.Id:N}.tmp");
        long bytes = 0;
        string sha256Hex;
        try
        {
            var client = httpClientFactory.CreateClient("Footage");
            using var response = await client.GetAsync(payload.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();

            await using (var input = await response.Content.ReadAsStreamAsync(ct))
            await using (var output = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[81920];
                int read;
                while ((read = await input.ReadAsync(buffer, ct)) > 0)
                {
                    bytes += read;
                    if (bytes > MaxBytes) throw new MediaException("Cảnh ở kho ngoài quá 500 MB");
                    sha.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), ct);
                }
                sha256Hex = Convert.ToHexStringLower(sha.GetHashAndReset());
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or MediaException)
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
            media.Status = MediaStatus.Failed;
            media.Error = "Không tải được cảnh từ kho ngoài, bạn thử lại nhé";
            await db.SaveChangesAsync(ct);
            return null;
        }

        job.Report(60, "Đang kiểm tra tệp");
        ProbeResult probe;
        try
        {
            probe = await Ffmpeg.ProbeAsync(tempPath, ct);
        }
        catch (MediaException ex)
        {
            File.Delete(tempPath);
            media.Status = MediaStatus.Failed;
            media.Error = ex.Message;
            await db.SaveChangesAsync(ct);
            return null;
        }
        if (probe.Kind is null)
        {
            File.Delete(tempPath);
            media.Status = MediaStatus.Failed;
            media.Error = "Tệp tải về không đúng định dạng";
            await db.SaveChangesAsync(ct);
            return null;
        }

        var extension = Path.GetExtension(new Uri(payload.DownloadUrl).AbsolutePath).TrimStart('.');
        if (extension.Length is 0 or > 5) extension = probe.Kind == MediaKind.Image ? "jpg" : "mp4";
        var relativePath = store.RelativePath(media.Id, "", extension);
        var finalPath = store.Resolve(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);
        File.Move(tempPath, finalPath);

        media.Kind = probe.Kind.Value;
        media.FilePath = relativePath;
        media.ContentType = probe.Kind == MediaKind.Image ? "image/jpeg" : "video/mp4";
        media.Bytes = bytes;
        media.Sha256 = sha256Hex;
        media.Width = probe.Width;
        media.Height = probe.Height;
        media.DurationMs = probe.DurationMs;
        await db.SaveChangesAsync(ct);

        job.Report(100, "Đang tạo bản xem nhanh");
        await queue.EnqueueAsync(ProcessMediaHandler.Type, new ProcessMediaPayload(media.Id), ct: ct);
        return null;
    }

    public async Task OnEndedAsync(JobContext job, JobStatus status, CancellationToken ct)
    {
        var payload = job.Payload<ImportFootagePayload>();
        var media = await db.MediaAssets.FirstOrDefaultAsync(x => x.Id == payload.MediaId, ct);
        if (media is null || media.Status != MediaStatus.Processing) return;
        media.Status = MediaStatus.Failed;
        media.Error = "Tải cảnh về bị dừng giữa chừng, bạn thử lại nhé";
        await db.SaveChangesAsync(ct);
    }
}
