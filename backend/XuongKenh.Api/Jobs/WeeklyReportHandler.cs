using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;

namespace XuongKenh.Api.Jobs;

/// <summary>Mỗi ngày 07:00: tạo báo cáo của TUẦN TRƯỚC (tuần đã qua hẳn) cho mỗi kênh, nếu chưa có — máy
/// tắt sáng thứ Hai thì thứ Ba chạy vẫn ra đúng báo cáo đó, vì công thức tính "tuần trước" không phụ
/// thuộc hôm nay là thứ mấy (tự kiểm mục 3). Chỉ dùng SQL (docs/20 mục 5): video tốt/tụt nhất theo lượt
/// xem mới nhất trong tuần, đoạn giữ chân tụt nhiều nhất, tiến độ so với lịch.</summary>
public class WeeklyReportHandler(AppDbContext db, TimeProvider clock) : IJobHandler
{
    public static string Type => "WeeklyReport";
    public static int MaxAttempts => 1;

    public async Task<object?> RunAsync(JobContext job, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var todayVn = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, RecurringScheduler.Zone).DateTime);
        var thisMonday = todayVn.AddDays(-DaysSinceMonday(todayVn.DayOfWeek));
        var lastMonday = thisMonday.AddDays(-7);

        var channelIds = await db.Channels.AsNoTracking().Select(x => x.Id).ToListAsync(ct);
        var created = 0;
        foreach (var channelId in channelIds)
        {
            var id = Guid.CreateVersion7(now);
            var rows = await db.Database.ExecuteSqlInterpolatedAsync($"""
                WITH week AS (
                    SELECT {channelId}::uuid AS channel_id,
                           {lastMonday}::date AS week_start,
                           ({lastMonday}::date::timestamp AT TIME ZONE 'Asia/Ho_Chi_Minh') AS week_start_ts,
                           (({lastMonday}::date + 7)::timestamp AT TIME ZONE 'Asia/Ho_Chi_Minh') AS week_end_ts
                ),
                published AS (
                    SELECT v.id, v.title, vp.platform,
                        CASE WHEN vp.platform = 'YouTube' THEN 'youTube' ELSE 'tikTok' END AS platform_json,
                        vp.views, vp.published_at
                    FROM video_posts vp
                    JOIN videos v ON v.id = vp.video_id
                    CROSS JOIN week w
                    WHERE v.channel_id = w.channel_id AND v.deleted_at IS NULL
                        AND vp.published_at >= w.week_start_ts AND vp.published_at < w.week_end_ts
                ),
                best AS (SELECT * FROM published ORDER BY views DESC NULLS LAST LIMIT 1),
                worst AS (SELECT * FROM published ORDER BY views ASC NULLS LAST LIMIT 1),
                scheduled AS (
                    SELECT count(*) AS n FROM videos v CROSS JOIN week w
                    WHERE v.channel_id = w.channel_id AND v.deleted_at IS NULL
                        AND v.publish_date >= w.week_start AND v.publish_date < (w.week_start + 7)
                ),
                retention_pairs AS (
                    SELECT rc.video_id, v.title, rc.platform, p.platform_json,
                        (pt->>'Ratio')::double precision AS ratio,
                        (pt->>'Watching')::double precision AS watching,
                        lag((pt->>'Watching')::double precision) OVER (PARTITION BY rc.video_id, rc.platform ORDER BY (pt->>'Ratio')::double precision) AS prev_watching,
                        lag((pt->>'Ratio')::double precision) OVER (PARTITION BY rc.video_id, rc.platform ORDER BY (pt->>'Ratio')::double precision) AS prev_ratio
                    FROM retention_curves rc
                    JOIN videos v ON v.id = rc.video_id
                    JOIN published p ON p.id = rc.video_id AND p.platform = rc.platform
                    CROSS JOIN LATERAL jsonb_array_elements(rc.points) AS pt
                ),
                worst_drop AS (
                    SELECT video_id, title, platform_json, prev_ratio AS start_ratio, ratio AS end_ratio, (prev_watching - watching) * 100 AS drop_percent
                    FROM retention_pairs
                    WHERE prev_watching IS NOT NULL
                    ORDER BY (prev_watching - watching) DESC
                    LIMIT 1
                )
                INSERT INTO weekly_reports (id, channel_id, week_start, numbers, lessons, created_at)
                SELECT {id}::uuid, w.channel_id, w.week_start,
                    jsonb_build_object(
                        'videosPublished', (SELECT count(DISTINCT id) FROM published),
                        'videosScheduled', (SELECT n FROM scheduled),
                        'bestVideo', (SELECT jsonb_build_object('id', id, 'title', title, 'platform', platform_json, 'views', views) FROM best),
                        'worstVideo', (SELECT jsonb_build_object('id', id, 'title', title, 'platform', platform_json, 'views', views) FROM worst),
                        'worstDrop', (SELECT jsonb_build_object('videoId', video_id, 'videoTitle', title, 'platform', platform_json,
                            'startRatio', start_ratio, 'endRatio', end_ratio, 'dropPercent', drop_percent) FROM worst_drop)
                    ),
                    '', {now}
                FROM week w
                ON CONFLICT (channel_id, week_start) DO NOTHING;
                """, ct);
            if (rows > 0) created++;
        }

        job.Report(100, $"Tạo {created} báo cáo tuần mới");
        return new { created };
    }

    /// <summary>Số ngày từ thứ Hai gần nhất (Hai=0 ... Chủ nhật=6), khác <see cref="RecurringScheduler"/>
    /// vì ở đây tính theo ngày trong tuần, không theo giờ trong ngày.</summary>
    private static int DaysSinceMonday(DayOfWeek day) => ((int)day + 6) % 7;
}
