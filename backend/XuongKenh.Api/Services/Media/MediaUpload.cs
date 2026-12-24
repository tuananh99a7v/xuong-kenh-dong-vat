using System.Security.Cryptography;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Media;

/// <summary>Ghi một tệp tải lên thẳng xuống đĩa, kiểm ruột tệp thật, rồi dựng một MediaAsset chưa lưu.
/// Dùng chung cho /api/media và /api/videos/{id}/scenes/{sceneId}/voice.</summary>
public static class MediaUpload
{
    private const long MaxBytes = 500L * 1024 * 1024;

    public static async Task<(MediaAsset? Asset, IResult? Error)> SaveAsync(
        IFormFile file, MediaKind kind, MediaOrigin origin, IMediaStore store, TimeProvider clock, CancellationToken ct)
    {
        if (file.Length == 0) return (null, Results.BadRequest());

        var originalExt = Path.GetExtension(file.FileName).TrimStart('.').ToLowerInvariant();
        if (originalExt == "svg" || string.Equals(file.ContentType, "image/svg+xml", StringComparison.OrdinalIgnoreCase))
            return (null, Results.Problem("Không nhận tệp SVG", statusCode: StatusCodes.Status400BadRequest));

        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        var tempPath = Path.Combine(store.TempDirectory, $"{id:N}.tmp");

        long bytes = 0;
        string sha256Hex;
        await using (var input = file.OpenReadStream())
        await using (var output = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[81920];
            int read;
            while ((read = await input.ReadAsync(buffer, ct)) > 0)
            {
                bytes += read;
                if (bytes > MaxBytes)
                {
                    output.Close();
                    File.Delete(tempPath);
                    return (null, Results.Problem("Tệp quá 500 MB", statusCode: StatusCodes.Status413PayloadTooLarge));
                }
                sha.AppendData(buffer, 0, read);
                await output.WriteAsync(buffer.AsMemory(0, read), ct);
            }
            sha256Hex = Convert.ToHexStringLower(sha.GetHashAndReset());
        }

        ProbeResult probe;
        try
        {
            probe = await Ffmpeg.ProbeAsync(tempPath, ct);
        }
        catch (MediaException ex)
        {
            File.Delete(tempPath);
            return (null, Results.Problem(ex.Message, statusCode: StatusCodes.Status422UnprocessableEntity));
        }
        if (probe.Kind is null || probe.Kind != kind)
        {
            File.Delete(tempPath);
            return (null, Results.Problem("Tệp không đúng định dạng đã chọn, bạn kiểm tra lại nhé", statusCode: StatusCodes.Status422UnprocessableEntity));
        }

        var extension = ExtensionFor(kind, originalExt);
        var relativePath = store.RelativePath(id, "", extension);
        var finalPath = store.Resolve(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);
        File.Move(tempPath, finalPath);

        var asset = new MediaAsset
        {
            Id = id,
            Kind = kind,
            Origin = origin,
            Status = MediaStatus.Processing,
            Title = file.FileName,
            FilePath = relativePath,
            ContentType = file.ContentType,
            Bytes = bytes,
            Sha256 = sha256Hex,
            Width = probe.Width,
            Height = probe.Height,
            DurationMs = probe.DurationMs,
            CreatedAt = now,
        };
        return (asset, null);
    }

    private static string ExtensionFor(MediaKind kind, string originalExt)
    {
        var allowed = kind switch
        {
            MediaKind.Video => (string[])["mp4", "webm", "mov", "mkv"],
            MediaKind.Image => ["jpg", "jpeg", "png", "webp"],
            MediaKind.Audio => ["mp3", "wav", "m4a", "ogg", "webm"],
            _ => [],
        };
        if (allowed.Contains(originalExt)) return originalExt;
        return kind switch
        {
            MediaKind.Video => "mp4",
            MediaKind.Image => "jpg",
            MediaKind.Audio => "wav",
            _ => "bin",
        };
    }
}
