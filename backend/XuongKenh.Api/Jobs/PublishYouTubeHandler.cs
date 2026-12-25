using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Media;
using XuongKenh.Api.Services.Platforms;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Api.Jobs;

public record PublishYouTubePayload(Guid PublicationId);

/// <summary>Tải lên nối tiếp theo docs/07 mục 1 + docs/14: đứt giữa chừng thì hỏi lại đã nhận tới đâu, gửi
/// tiếp đúng chỗ đó, không bao giờ tạo video thứ hai.</summary>
public class PublishYouTubeHandler(AppDbContext db, IMediaStore store, PlatformTokenService tokens,
    IEnumerable<IVideoPublisher> publishers, TokenVault vault, JobQueue queue, TimeProvider clock, IOptions<GoogleOptions> options) : IJobHandler
{
    public static string Type => "PublishYouTube";
    public static int MaxAttempts => 5;

    private int ChunkSize => options.Value.UploadChunkBytes;

    public async Task<object?> RunAsync(JobContext job, CancellationToken ct)
    {
        var payload = job.Payload<PublishYouTubePayload>();
        var pub = await db.Publications.FirstOrDefaultAsync(x => x.Id == payload.PublicationId, ct);
        if (pub is null) return null; // Video hoặc lần đăng đã bị xóa giữa chừng.
        if (pub.Status is not (PublicationStatus.Queued or PublicationStatus.Uploading)) return null; // đã xong/đã hủy

        var now = clock.GetUtcNow();
        if (pub.Mode == PublishMode.Schedule && pub.PublishAt is { } at && at - now < TimeSpan.FromMinutes(5))
        {
            await FailAsync(pub, "Đã qua giờ hẹn, chọn giờ mới", ct);
            return null;
        }

        var account = await db.ConnectedAccounts.FirstOrDefaultAsync(x => x.Id == pub.AccountId, ct);
        if (account is null) { await FailAsync(pub, "Không còn thấy tài khoản đã nối", ct); return null; }

        var render = await db.Renders.AsNoTracking().Include(x => x.Asset).FirstOrDefaultAsync(x => x.Id == pub.RenderId, ct);
        if (render?.Asset is null) { await FailAsync(pub, "Không còn thấy bản dựng để đăng", ct); return null; }
        var filePath = store.Resolve(render.Asset.FilePath);
        if (!File.Exists(filePath)) { await FailAsync(pub, "Tệp bản dựng không còn trên ổ đĩa", ct); return null; }
        var fileSize = new FileInfo(filePath).Length;

        var publisher = publishers.First(p => p.Platform == pub.Platform);
        string accessToken;
        try
        {
            accessToken = await tokens.GetAccessTokenAsync(account, ct);
        }
        catch (PlatformNeedsLoginException)
        {
            await FailAsync(pub, "Tài khoản YouTube cần nối lại", ct);
            return null;
        }

        var metadata = new VideoMetadata(pub.Title, pub.Description, pub.Tags, pub.MadeForKids, pub.SyntheticMedia, pub.PaidPromotion,
            PrivacyStatus: pub.Mode == PublishMode.Now ? "public" : "private",
            PublishAt: pub.Mode == PublishMode.Schedule ? pub.PublishAt : null);

        string uploadUrl;
        long resumeFrom = 0;
        if (pub.Status == PublicationStatus.Queued)
        {
            uploadUrl = await publisher.CreateUploadSessionAsync(accessToken, metadata, fileSize, ct);
            pub.UploadUrlEnc = vault.Protect(uploadUrl);
            pub.Status = PublicationStatus.Uploading;
            pub.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
        }
        else
        {
            uploadUrl = vault.Unprotect(pub.UploadUrlEnc!);
            var resume = await publisher.QueryResumeAsync(accessToken, uploadUrl, fileSize, ct);
            if (resume.SessionExpired)
            {
                uploadUrl = await publisher.CreateUploadSessionAsync(accessToken, metadata, fileSize, ct);
                pub.UploadUrlEnc = vault.Protect(uploadUrl);
                await db.SaveChangesAsync(ct);
                resumeFrom = 0;
            }
            else if (resume.ExternalId is { } alreadyUploaded)
            {
                // Worker trước đã gửi hết tệp nhưng chết trước khi kịp ghi externalId — khỏi gửi lại từ đầu.
                await MoveToProcessingAsync(pub, alreadyUploaded, ct);
                job.Report(100, "Đã tải lên, đang chờ YouTube xử lý");
                return new { externalId = alreadyUploaded };
            }
            else
            {
                resumeFrom = resume.ReceivedBytes;
            }
        }

        string? externalId = null;
        await using (var stream = File.OpenRead(filePath))
        {
            stream.Seek(resumeFrom, SeekOrigin.Begin);
            var buffer = new byte[ChunkSize];
            var offset = resumeFrom;
            while (offset < fileSize)
            {
                ct.ThrowIfCancellationRequested();
                var toRead = (int)Math.Min(ChunkSize, fileSize - offset);
                var read = await ReadFullyAsync(stream, buffer, toRead, ct);
                var chunk = read == buffer.Length ? buffer : buffer[..read];

                ChunkUploadResult result;
                try
                {
                    result = await publisher.UploadChunkAsync(accessToken, uploadUrl, chunk, offset, fileSize, ct);
                }
                catch (HttpRequestException ex)
                {
                    throw new JobRetryException($"Mất kết nối khi tải lên YouTube: {ex.Message}");
                }

                offset += read;
                job.Report((int)(offset * 100 / fileSize), $"Đang tải lên YouTube ({offset:N0}/{fileSize:N0} byte)");
                if (result.Completed)
                {
                    externalId = result.ExternalId;
                    break;
                }
            }
        }

        if (externalId is null) throw new JobRetryException("YouTube chưa xác nhận đã nhận đủ tệp");
        await MoveToProcessingAsync(pub, externalId, ct);
        job.Report(100, "Đã tải lên, đang chờ YouTube xử lý");
        return new { externalId };
    }

    private static async Task<int> ReadFullyAsync(FileStream stream, byte[] buffer, int count, CancellationToken ct)
    {
        var total = 0;
        while (total < count)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(total, count - total), ct);
            if (read == 0) break; // hết tệp
            total += read;
        }
        return total;
    }

    private async Task MoveToProcessingAsync(Publication pub, string externalId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        pub.ExternalId = externalId;
        pub.Status = PublicationStatus.Processing;
        pub.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        await queue.EnqueueAsync(CheckPublicationHandler.Type, new CheckPublicationPayload(pub.Id, Attempt: 0), videoId: pub.VideoId,
            dedupeKey: $"CheckPublication:{pub.Id}:0", runAt: now, ct: ct);
    }

    private async Task FailAsync(Publication pub, string message, CancellationToken ct)
    {
        pub.Status = PublicationStatus.Failed;
        pub.Error = message;
        pub.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    public async Task OnEndedAsync(JobContext job, JobStatus status, CancellationToken ct)
    {
        if (status is not (JobStatus.Failed or JobStatus.Canceled)) return;
        var payload = job.Payload<PublishYouTubePayload>();
        var pub = await db.Publications.FirstOrDefaultAsync(x => x.Id == payload.PublicationId, ct);
        if (pub is null || pub.Status is not (PublicationStatus.Queued or PublicationStatus.Uploading)) return;
        pub.Status = PublicationStatus.Failed;
        pub.Error = status == JobStatus.Canceled ? "Đã hủy" : "Việc gặp lỗi khi đăng, xem lại rồi đăng lại nhé";
        pub.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }
}
