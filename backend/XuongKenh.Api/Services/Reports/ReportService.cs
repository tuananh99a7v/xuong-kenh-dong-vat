using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services.Metrics;
using XuongKenh.Api.Services.Render;

namespace XuongKenh.Api.Services.Reports;

/// <summary>Số của bảng `weekly_reports.numbers` (prompt 20 mục 5), tính hẳn bằng SQL trong
/// `WeeklyReportHandler` — đọc ở tầng API và khi xin Claude nhận xét bằng cùng khuôn này.</summary>
public record ReportVideoNumbers(Guid Id, string Title, string Platform, long? Views);

/// <summary>Đoạn tụt nhiều nhất của đường giữ chân trong các video đăng tuần đó — không chỉ ra đúng một
/// cảnh cụ thể (cần nối với bản dựng, việc đó đã làm riêng cho từng video ở `/so-lieu`), chỉ nêu tỉ lệ
/// thời lượng và video liên quan, đủ để biết "xem ở đâu hay bỏ đi".</summary>
public record ReportDropNumbers(Guid VideoId, string VideoTitle, string Platform, double StartRatio, double EndRatio, double DropPercent);

public record WeeklyNumbers(int VideosPublished, int VideosScheduled,
    ReportVideoNumbers? BestVideo, ReportVideoNumbers? WorstVideo, ReportDropNumbers? WorstDrop)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Chỗ duy nhất đọc cột `weekly_reports.numbers` — dùng chung cho API lẫn câu lệnh gửi Claude,
    /// để không có hai nơi hiểu khác nhau cùng một cột.</summary>
    public static WeeklyNumbers Parse(string json) =>
        JsonSerializer.Deserialize<WeeklyNumbers>(json, Json) ?? new WeeklyNumbers(0, 0, null, null, null);
}

/// <summary>Một nhóm trong bản so (ví dụ một nhóm động vật), riêng theo nền tảng. Dưới 5 video thì
/// <see cref="Ranked"/> là false — "chưa đủ để kết luận", không xếp hạng (docs/20 mục 4).</summary>
public record ReportGroupRow(string GroupKey, double? MedianViews, int VideoCount, bool Ranked);

public record ReportDimension(string Dimension, List<ReportGroupRow> YouTube, List<ReportGroupRow> TikTok);

public record ReportSummary(int AgeHours, List<ReportDimension> Dimensions);

/// <summary>So video cùng tuổi bằng trung vị, không bằng trung bình, để một video nổi bất thường không
/// kéo lệch cả nhóm (prompt 20 mục 3).</summary>
public class ReportService(AppDbContext db)
{
    private const int MinVideosToRank = 5;
    private const int AgeWindowHours = 48;
    private static readonly TimeZoneInfo Zone = RecurringScheduler.Zone;

    public async Task<ReportSummary> SummaryAsync(Guid channelId, int ageHours, CancellationToken ct)
    {
        var videos = await db.Videos.AsNoTracking().Where(x => x.ChannelId == channelId)
            .Select(x => new { x.Id, x.Group, x.Format, x.HookType, Posts = x.Posts.Select(p => new { p.Platform, p.PublishedAt }).ToList() })
            .ToListAsync(ct);

        var videoIds = videos.Select(x => x.Id).ToHashSet();
        var lower = ageHours - AgeWindowHours;
        var upper = ageHours + AgeWindowHours;
        // Mỗi (video, nền tảng) chỉ lấy đúng một mốc gần tuổi mục tiêu nhất; không có mốc nào trong
        // khoảng thì video đó không được tính (tự kiểm mục 1: video mới đăng 1 ngày không lọt vào bản so 7 ngày).
        var nearest = (await db.MetricSnapshots.AsNoTracking()
                .Where(s => videoIds.Contains(s.VideoId) && s.AgeHours != null && s.AgeHours >= lower && s.AgeHours <= upper)
                .ToListAsync(ct))
            .GroupBy(s => (s.VideoId, s.Platform))
            .ToDictionary(g => g.Key, g => g.OrderBy(s => Math.Abs(s.AgeHours!.Value - ageHours)).First());

        // Nạp sẵn Publication/Render cho cả kênh một lượt thay vì hỏi từng cặp (video, nền tảng) một — trước
        // đây mỗi video một lượt tự chờ 1-2 truy vấn tuần tự, kênh nhiều video thì chậm thấy rõ.
        var renderIndex = await RenderLookup.BuildIndexAsync(db, videoIds, ct);

        var candidates = new List<Candidate>();
        foreach (var video in videos)
        {
            foreach (var post in video.Posts)
            {
                if (post.PublishedAt is not { } publishedAt) continue;
                if (!nearest.TryGetValue((video.Id, post.Platform), out var snapshot)) continue;
                // Chưa biết lượt xem (nhập tay bỏ trống, hay Analytics/YouTube không trả viewCount) khác hẳn
                // 0 lượt xem thật — tính thành 0 sẽ kéo lệch trung vị đúng điều mục 3 muốn tránh.
                if (snapshot.Views is not { } views) continue;

                var weekday = TimeZoneInfo.ConvertTime(publishedAt, Zone).DayOfWeek;
                var render = renderIndex.Find(video.Id, post.Platform, publishedAt);
                double? lengthSeconds = render is { Scenes.Count: > 0 } ? render.Scenes.Sum(x => x.Frames) / (double)Subtitles.Fps : null;

                candidates.Add(new Candidate(post.Platform, video.Group, video.Format,
                    video.HookType.Length > 0 ? video.HookType : "chua-chon", weekday, lengthSeconds, views));
            }
        }

        List<ReportDimension> dimensions =
        [
            Build("group", candidates, c => c.Group),
            Build("format", candidates, c => c.Format),
            Build("hookType", candidates, c => c.HookType),
            Build("length", candidates, c => c.LengthSeconds is { } s ? LengthBucket(s) : null),
            Build("weekday", candidates, c => ((int)c.Weekday).ToString()),
        ];
        return new ReportSummary(ageHours, dimensions);
    }

    private static string LengthBucket(double seconds) => seconds switch
    {
        < 30 => "duoi-30",
        <= 45 => "30-45",
        _ => "tren-45",
    };

    private static ReportDimension Build(string dimension, List<Candidate> candidates, Func<Candidate, string?> keyOf)
    {
        List<ReportGroupRow> ForPlatform(Platform platform) =>
            [.. candidates.Where(c => c.Platform == platform)
                .Select(c => (Key: keyOf(c), c.Views))
                .Where(x => x.Key is not null)
                .GroupBy(x => x.Key!)
                .Select(g =>
                {
                    var views = g.Select(x => x.Views).OrderBy(x => x).ToList();
                    return new ReportGroupRow(g.Key, Median(views), views.Count, views.Count >= MinVideosToRank);
                })
                .OrderByDescending(x => x.Ranked).ThenByDescending(x => x.MedianViews ?? -1)];

        return new ReportDimension(dimension, ForPlatform(Platform.YouTube), ForPlatform(Platform.TikTok));
    }

    private static double? Median(List<long> sortedAscending)
    {
        if (sortedAscending.Count == 0) return null;
        var mid = sortedAscending.Count / 2;
        return sortedAscending.Count % 2 == 1
            ? sortedAscending[mid]
            : (sortedAscending[mid - 1] + sortedAscending[mid]) / 2.0;
    }

    private record Candidate(Platform Platform, string Group, string Format, string HookType, DayOfWeek Weekday, double? LengthSeconds, long Views);
}
