using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Refit;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Platforms;

public interface IYouTubeVideoStatsApi
{
    [Get("/youtube/v3/videos?part=snippet,statistics")]
    Task<YouTubeVideoStatsListResponse> ListAsync([Header("Authorization")] string bearer, [AliasAs("id")] string ids, CancellationToken ct);
}

/// <summary>reports.query của YouTube Analytics (docs/07 mục 1): lượt xem nhanh lấy từ videos.list, số chi
/// tiết (engagedViews..) và đường giữ chân chậm 48-72 giờ phải qua đây.</summary>
public interface IYouTubeAnalyticsApi
{
    [Get("/v2/reports")]
    Task<YouTubeAnalyticsReport> QueryAsync([Header("Authorization")] string bearer,
        [AliasAs("ids")] string ids, [AliasAs("startDate")] string startDate, [AliasAs("endDate")] string endDate,
        [AliasAs("metrics")] string metrics, [AliasAs("dimensions")] string dimensions,
        [AliasAs("filters")] string filters, CancellationToken ct);
}

public record YouTubeVideoStatsListResponse(List<YouTubeVideoStatsItem> Items);
public record YouTubeVideoStatsItem(string Id, YouTubeVideoSnippetPart? Snippet, YouTubeVideoStatisticsPart? Statistics);
public record YouTubeVideoStatisticsPart(
    [property: JsonPropertyName("viewCount")] string? ViewCount,
    [property: JsonPropertyName("likeCount")] string? LikeCount,
    [property: JsonPropertyName("commentCount")] string? CommentCount);

public record YouTubeAnalyticsReport(List<List<JsonElement>>? Rows);

public record YouTubeVideoStats(long? Views, long? Likes, long? Comments, DateTimeOffset? PublishedAt);
public record YouTubeAnalyticsMetrics(long? EngagedViews, double? AverageViewPercentage, double? AverageViewSeconds, long? Shares, long? SubscribersGained);

/// <summary>Gói gọn videos.list (nhanh, công khai, bất kỳ video nào) và YouTube Analytics (riêng của kênh đã
/// nối, chậm 48-72 giờ) cho SyncMetricsHandler. Mỗi lô tối đa 50 mã theo đúng giới hạn docs/07 mục 1.</summary>
public class YouTubeMetricsClient(IYouTubeVideoStatsApi stats, IYouTubeAnalyticsApi analytics)
{
    public const int MaxBatch = 50;

    public async Task<Dictionary<string, YouTubeVideoStats>> GetVideoStatsAsync(string accessToken, IReadOnlyList<string> externalIds, CancellationToken ct)
    {
        var result = new Dictionary<string, YouTubeVideoStats>();
        var response = await stats.ListAsync($"Bearer {accessToken}", string.Join(',', externalIds), ct);
        foreach (var item in response.Items)
        {
            result[item.Id] = new YouTubeVideoStats(
                ParseLong(item.Statistics?.ViewCount),
                ParseLong(item.Statistics?.LikeCount),
                ParseLong(item.Statistics?.CommentCount),
                item.Snippet?.PublishedAt);
        }
        return result;
    }

    /// <summary>dimensions=video gộp nhiều video trong một lần gọi; video không thuộc kênh đã nối thì đơn
    /// giản không có dòng nào trả về (không phải lỗi) — tự nhiên khớp mục 4 "mã không thuộc kênh đã nối thì
    /// chỉ lấy lượt xem công khai" vì videos.list ở trên vẫn chạy bình thường.</summary>
    public async Task<Dictionary<string, YouTubeAnalyticsMetrics>> GetChannelMetricsAsync(
        string accessToken, IReadOnlyList<string> externalIds, DateOnly since, DateOnly until, CancellationToken ct)
    {
        var report = await analytics.QueryAsync($"Bearer {accessToken}", "channel==MINE",
            since.ToString("yyyy-MM-dd"), until.ToString("yyyy-MM-dd"),
            "engagedViews,averageViewPercentage,averageViewDuration,subscribersGained,shares",
            "video", $"video=={string.Join(',', externalIds)}", ct);

        var result = new Dictionary<string, YouTubeAnalyticsMetrics>();
        foreach (var row in report.Rows ?? [])
        {
            if (row.Count < 6) continue;
            var id = row[0].GetString();
            if (id is null) continue;
            result[id] = new YouTubeAnalyticsMetrics(
                row[1].GetInt64(), row[2].GetDouble(), row[3].GetDouble(), row[5].GetInt64(), row[4].GetInt64());
        }
        return result;
    }

    /// <summary>Đường giữ chân của một video, chỉ hỏi được từng video một (elapsedVideoTimeRatio không gộp
    /// được nhiều mã — docs/07 mục 1). Null là Analytics chưa có dữ liệu cho video này.</summary>
    public async Task<List<RetentionPoint>?> GetRetentionAsync(string accessToken, string externalId, DateOnly since, DateOnly until, CancellationToken ct)
    {
        var report = await analytics.QueryAsync($"Bearer {accessToken}", "channel==MINE",
            since.ToString("yyyy-MM-dd"), until.ToString("yyyy-MM-dd"),
            "audienceWatchRatio,relativeRetentionPerformance", "elapsedVideoTimeRatio", $"video=={externalId}", ct);

        if (report.Rows is not { Count: > 0 } rows) return null;
        return [.. rows.Where(r => r.Count >= 3).Select(r => new RetentionPoint { Ratio = r[0].GetDouble(), Watching = r[2].GetDouble() })];
    }

    private static long? ParseLong(string? text) => long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
}
