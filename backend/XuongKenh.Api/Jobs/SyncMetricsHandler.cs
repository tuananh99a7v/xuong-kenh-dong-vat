using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Metrics;
using XuongKenh.Api.Services.Platforms;

namespace XuongKenh.Api.Jobs;

/// <summary>Mỗi đêm 05:00 và khi bấm "Lấy số liệu ngay": videos.list cho lượt xem/thích/bình luận gần thời
/// gian thực, YouTube Analytics cho số chi tiết (chậm 48-72 giờ, có thể hết lượt gọi — lỗi ở bước nào chỉ bỏ
/// qua bước đó, không làm mất số đã lấy được ở bước trước, tự kiểm tra mục 1).</summary>
public class SyncMetricsHandler(AppDbContext db, PlatformTokenService tokens, MetricsWriter writer,
    YouTubeMetricsClient youtube, TimeProvider clock, ILogger<SyncMetricsHandler> logger) : IJobHandler
{
    public static string Type => "SyncMetrics";
    public static int MaxAttempts => 1;

    private static readonly TimeSpan RetentionMinAge = TimeSpan.FromDays(3);
    private static readonly TimeSpan RetentionMaxAge = TimeSpan.FromDays(60);

    public async Task<object?> RunAsync(JobContext job, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var accounts = await db.ConnectedAccounts.AsNoTracking()
            .Where(x => x.Platform == Platform.YouTube && x.Status == AccountStatus.Active).ToListAsync(ct);

        var posts = await db.VideoPosts
            .Where(x => x.Platform == Platform.YouTube && x.ExternalId != null)
            .ToListAsync(ct);

        var written = 0;
        var retentionWritten = 0;

        foreach (var account in accounts)
        {
            string accessToken;
            try
            {
                accessToken = await tokens.GetAccessTokenAsync(account, ct);
            }
            catch (PlatformNeedsLoginException)
            {
                job.Report(100, "Tài khoản YouTube cần nối lại");
                continue;
            }

            foreach (var chunk in Chunk(posts, YouTubeMetricsClient.MaxBatch))
            {
                var ids = chunk.Select(x => x.ExternalId!).ToList();
                Dictionary<string, YouTubeVideoStats> stats;
                try
                {
                    stats = await youtube.GetVideoStatsAsync(accessToken, ids, ct);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "videos.list lỗi, bỏ qua lô {Ids}", string.Join(',', ids));
                    continue;
                }

                var analyticsByVideo = new Dictionary<string, YouTubeAnalyticsMetrics>();
                try
                {
                    analyticsByVideo = await youtube.GetChannelMetricsAsync(accessToken, ids, now.AddDays(-30).ToDateOnly(), now.ToDateOnly(), ct);
                }
                catch (Exception ex)
                {
                    // Phần videos.list đã lấy được vẫn ghi lại; chỉ các cột riêng của Analytics để trống.
                    logger.LogWarning(ex, "YouTube Analytics lỗi (có thể hết lượt gọi), các cột engagedViews.. để trống cho lô này");
                }

                foreach (var post in chunk)
                {
                    if (!stats.TryGetValue(post.ExternalId!, out var s)) continue;
                    analyticsByVideo.TryGetValue(post.ExternalId!, out var a);
                    var values = new MetricValues(s.Views, a?.EngagedViews, s.Likes, s.Comments, a?.Shares,
                        a?.AverageViewPercentage, a?.AverageViewSeconds, a?.SubscribersGained);
                    if (await writer.RecordAsync(post.VideoId, Platform.YouTube, values, isManual: false, ct)) written++;
                    if (s.PublishedAt is { } publishedAt && post.PublishedAt is null)
                        await db.VideoPosts.Where(x => x.VideoId == post.VideoId && x.Platform == Platform.YouTube)
                            .ExecuteUpdateAsync(set => set.SetProperty(x => x.PublishedAt, publishedAt), ct);
                }
            }

            var retentionCandidates = posts.Where(x => x.PublishedAt is { } at && now - at >= RetentionMinAge && now - at <= RetentionMaxAge);
            foreach (var post in retentionCandidates)
            {
                try
                {
                    var points = await youtube.GetRetentionAsync(accessToken, post.ExternalId!, post.PublishedAt!.Value.ToDateOnly(), now.ToDateOnly(), ct);
                    if (points is { Count: > 0 })
                    {
                        await writer.WriteRetentionAsync(post.VideoId, Platform.YouTube, points, ct);
                        retentionWritten++;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Đường giữ chân lỗi cho {Id}, bỏ qua", post.ExternalId);
                }
            }
        }

        job.Report(100, "Xong");
        return new { written, retentionWritten };
    }

    private static IEnumerable<List<VideoPost>> Chunk(List<VideoPost> items, int size)
    {
        for (var i = 0; i < items.Count; i += size) yield return items.GetRange(i, Math.Min(size, items.Count - i));
    }
}

file static class DateTimeOffsetExtensions
{
    public static DateOnly ToDateOnly(this DateTimeOffset value) => DateOnly.FromDateTime(value.UtcDateTime);
}
