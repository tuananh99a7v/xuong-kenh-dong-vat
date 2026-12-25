using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Platforms;

namespace XuongKenh.Api.Jobs;

public record CheckPublicationPayload(Guid PublicationId, int Attempt);

/// <summary>Chờ YouTube xử lý rồi công khai đúng giờ hẹn: tự xếp một việc MỚI với run_at muộn hơn và
/// dedupe_key kèm số lần hỏi (docs/14 mục 5), vì chờ tới giờ công khai có thể mất nhiều ngày.</summary>
public class CheckPublicationHandler(AppDbContext db, PlatformTokenService tokens, IEnumerable<IVideoPublisher> publishers,
    JobQueue queue, TimeProvider clock) : IJobHandler
{
    public static string Type => "CheckPublication";
    public static int MaxAttempts => 1;

    public async Task<object?> RunAsync(JobContext job, CancellationToken ct)
    {
        var payload = job.Payload<CheckPublicationPayload>();
        var pub = await db.Publications.FirstOrDefaultAsync(x => x.Id == payload.PublicationId, ct);
        if (pub is null || pub.Status is PublicationStatus.Published or PublicationStatus.Failed or PublicationStatus.Canceled) return null;
        if (pub.ExternalId is not { } externalId) return null;

        var now = clock.GetUtcNow();
        var account = await db.ConnectedAccounts.FirstOrDefaultAsync(x => x.Id == pub.AccountId, ct);
        if (account is null) { await FailAsync(pub, "Không còn thấy tài khoản đã nối", ct); return null; }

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

        var remote = await publisher.GetStatusAsync(accessToken, externalId, ct);
        if (remote is null) { await FailAsync(pub, "Video không còn thấy trên YouTube", ct); return null; }
        if (remote.UploadStatus is "failed" or "rejected") { await FailAsync(pub, $"YouTube từ chối video: {remote.UploadStatus}", ct); return null; }

        if (remote.PrivacyStatus == "public")
        {
            var video = await db.Videos.FirstAsync(x => x.Id == pub.VideoId, ct);
            var post = await db.VideoPosts.FirstOrDefaultAsync(x => x.VideoId == pub.VideoId && x.Platform == pub.Platform, ct);
            if (post is null)
            {
                post = new VideoPost { VideoId = pub.VideoId, Platform = pub.Platform };
                db.VideoPosts.Add(post);
            }
            post.Url = $"https://www.youtube.com/shorts/{externalId}";
            post.ExternalId = externalId;
            post.PublishedAt = remote.PublishedAt ?? now;
            video.Stage = VideoStage.Posted;
            // Worker ghi video_posts thì cũng đổi updated_at, để tab đang mở với bản cũ nhận 409 thay vì
            // ghi đè link vừa có (docs/14 mục 7).
            video.UpdatedAt = now;
            pub.Status = PublicationStatus.Published;
            pub.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            job.Report(100, "Đã công khai trên YouTube");
            return new { published = true };
        }

        pub.Status = remote.UploadStatus == "processed" && pub.Mode == PublishMode.Schedule
            ? PublicationStatus.Scheduled
            : PublicationStatus.Processing;
        pub.UpdatedAt = now;
        await db.SaveChangesAsync(ct);

        var attempt = payload.Attempt + 1;
        var delay = TimeSpan.FromMinutes(Math.Min(60, 2 * attempt));
        await queue.EnqueueAsync(Type, new CheckPublicationPayload(pub.Id, attempt), videoId: pub.VideoId,
            dedupeKey: $"CheckPublication:{pub.Id}:{attempt}", runAt: now + delay, ct: ct);
        job.Report(100, "Đang chờ YouTube xử lý/công khai");
        return new { stillWaiting = true };
    }

    private async Task FailAsync(Publication pub, string message, CancellationToken ct)
    {
        pub.Status = PublicationStatus.Failed;
        pub.Error = message;
        pub.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }
}
