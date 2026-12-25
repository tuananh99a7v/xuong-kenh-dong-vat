using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Metrics;

/// <summary>Một lần đọc số liệu, từ API thật hoặc nhập tay. Trường để trống là chưa biết, không phải 0 —
/// MetricsWriter không bao giờ ghi 0 thay cho trống.</summary>
public record MetricValues(
    long? Views = null,
    long? EngagedViews = null,
    long? Likes = null,
    long? Comments = null,
    long? Shares = null,
    double? AverageViewPercentage = null,
    double? AverageViewSeconds = null,
    long? NewFollowers = null);

/// <summary>Chỗ duy nhất ghi metric_snapshots/retention_curves và cập nhật số mới nhất vào video_posts
/// (docs/04 mục 4: PUT /api/videos/{id} từ nay không còn ghi số liệu). Không bao giờ ghi đè một trường đã có
/// bằng null — chạy lại hay Analytics trả rỗng không được làm mất số mới nhất đã có (tự kiểm tra mục 1-2).</summary>
public class MetricsWriter(AppDbContext db, TimeProvider clock)
{
    /// <summary>Video chưa có dòng video_posts (chưa dán link/chưa đăng) thì bỏ qua, không có gì để gắn mốc vào.</summary>
    public async Task<bool> RecordAsync(Guid videoId, Platform platform, MetricValues values, bool isManual, CancellationToken ct)
    {
        var post = await db.VideoPosts.FirstOrDefaultAsync(x => x.VideoId == videoId && x.Platform == platform, ct);
        if (post is null) return false;

        var now = clock.GetUtcNow();
        var ageHours = post.PublishedAt is { } publishedAt ? (int?)Math.Max(0, (int)(now - publishedAt).TotalHours) : null;

        db.MetricSnapshots.Add(new MetricSnapshot
        {
            VideoId = videoId,
            Platform = platform,
            CapturedAt = now,
            AgeHours = ageHours,
            Views = values.Views,
            EngagedViews = values.EngagedViews,
            Likes = values.Likes,
            Comments = values.Comments,
            Shares = values.Shares,
            AverageViewPercentage = values.AverageViewPercentage,
            AverageViewSeconds = values.AverageViewSeconds,
            NewFollowers = values.NewFollowers,
            IsManual = isManual,
        });

        post.Views = values.Views ?? post.Views;
        post.Likes = values.Likes ?? post.Likes;
        post.Retention = values.AverageViewPercentage ?? post.Retention;
        post.NewFollowers = values.NewFollowers ?? post.NewFollowers;

        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Đường giữ chân luôn thay toàn bộ ở lần lấy mới nhất (không cộng dồn như metric_snapshots).</summary>
    public async Task WriteRetentionAsync(Guid videoId, Platform platform, List<RetentionPoint> points, CancellationToken ct)
    {
        var curve = await db.RetentionCurves.FirstOrDefaultAsync(x => x.VideoId == videoId && x.Platform == platform, ct);
        if (curve is null)
        {
            curve = new RetentionCurve { VideoId = videoId, Platform = platform };
            db.RetentionCurves.Add(curve);
        }
        curve.Points = points;
        curve.FetchedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }
}
