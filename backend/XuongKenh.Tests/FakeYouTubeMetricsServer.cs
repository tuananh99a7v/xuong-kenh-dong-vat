using System.Net;
using System.Web;

namespace XuongKenh.Tests;

/// <summary>Giả videos.list (statistics,snippet) và YouTube Analytics reports.query cho SyncMetricsHandler.
/// Mỗi mã video cấu hình số liệu riêng; AnalyticsQuotaExceeded mô phỏng hết lượt gọi (403) để kiểm tra mốc
/// đã lấy từ videos.list không bị mất (tự kiểm tra mục 1).</summary>
public sealed class FakeYouTubeMetricsServer
{
    public record VideoStat(long? Views, long? Likes, long? Comments, DateTimeOffset? PublishedAt);
    public record AnalyticsRow(long EngagedViews, double AverageViewPercentage, double AverageViewSeconds, long SubscribersGained, long Shares);

    public Dictionary<string, VideoStat> Stats { get; } = [];
    public Dictionary<string, AnalyticsRow> Channel { get; } = [];
    public Dictionary<string, List<(double Ratio, double Watching)>> Retention { get; } = [];
    public bool AnalyticsQuotaExceeded { get; set; }
    public int VideoListCalls { get; private set; }
    public int AnalyticsCalls { get; private set; }

    public HttpResponseMessage HandleVideoList(HttpRequestMessage request)
    {
        VideoListCalls++;
        var query = HttpUtility.ParseQueryString(request.RequestUri!.Query);
        var ids = (query["id"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
        var items = ids.Where(Stats.ContainsKey).Select(id =>
        {
            var s = Stats[id];
            var publishedAt = s.PublishedAt is { } at ? $"\"{at:yyyy-MM-ddTHH:mm:ssZ}\"" : "null";
            return $$$"""{"id":"{{{id}}}","snippet":{"publishedAt":{{{publishedAt}}}},"statistics":{"viewCount":"{{{s.Views}}}","likeCount":"{{{s.Likes}}}","commentCount":"{{{s.Comments}}}"}}""";
        });
        return FakeHttpHandler.Json(HttpStatusCode.OK, $$$"""{"items":[{{{string.Join(',', items)}}}]}""");
    }

    public HttpResponseMessage HandleAnalytics(HttpRequestMessage request)
    {
        AnalyticsCalls++;
        if (AnalyticsQuotaExceeded) return FakeHttpHandler.Json(HttpStatusCode.Forbidden, """{"error":{"errors":[{"reason":"quotaExceeded"}]}}""");

        var query = HttpUtility.ParseQueryString(request.RequestUri!.Query);
        var dimensions = query["dimensions"];
        var filters = query["filters"] ?? "";
        var ids = filters.Replace("video==", "", StringComparison.Ordinal).Split(',', StringSplitOptions.RemoveEmptyEntries);

        List<string> rows;
        if (dimensions == "video")
        {
            rows = [.. ids.Where(Channel.ContainsKey).Select(id =>
            {
                var a = Channel[id];
                return $"[\"{id}\",{a.EngagedViews},{a.AverageViewPercentage},{a.AverageViewSeconds},{a.SubscribersGained},{a.Shares}]";
            })];
        }
        else
        {
            var id = ids.FirstOrDefault() ?? "";
            rows = Retention.TryGetValue(id, out var points) ? [.. points.Select(p => $"[{p.Ratio},0,{p.Watching}]")] : [];
        }
        return FakeHttpHandler.Json(HttpStatusCode.OK, $$"""{"rows":[{{string.Join(',', rows)}}]}""");
    }
}
