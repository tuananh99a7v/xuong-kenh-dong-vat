using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Endpoints;

public static class ChannelEndpoints
{
    public static void MapChannel(this RouteGroupBuilder api)
    {
        api.MapGet("/settings", async (AppDbContext db, CancellationToken ct) =>
            SettingsDto.From(await db.Settings.AsNoTracking().SingleAsync(ct)));

        api.MapPut("/settings", async (SettingsDto request, AppDbContext db, CancellationToken ct) =>
        {
            var settings = await db.Settings.SingleAsync(ct);
            settings.Name = request.Name.Trim();
            settings.Angle = request.Angle.Trim();
            settings.PostDays = [.. request.PostDays.Where(x => x is >= 0 and <= 6).Distinct()];
            settings.PostTime = request.PostTime;
            settings.Pace = request.Pace;
            await db.SaveChangesAsync(ct);
            return SettingsDto.From(settings);
        });

        // Lượt xem của một video là tổng trên các nền tảng đã đăng.
        api.MapGet("/stats", async (AppDbContext db, CancellationToken ct) =>
        {
            var rows = await db.Videos.AsNoTracking()
                .Select(x => new { x.Id, x.Title, x.Group, x.Format, Views = x.Posts.Sum(p => p.Views ?? 0) })
                .Where(x => x.Views > 0)
                .OrderByDescending(x => x.Views).ThenBy(x => x.Id)
                .ToListAsync(ct);
            var platforms = await db.Videos.AsNoTracking().SelectMany(x => x.Posts).Where(x => x.Views > 0)
                .GroupBy(x => x.Platform)
                .Select(g => new { Platform = g.Key, Average = g.Average(x => (double)x.Views!.Value), Count = g.Count() })
                .ToListAsync(ct);

            List<StatRow> Group(Func<int, string> key) =>
                [.. rows.Select((x, n) => (Key: key(n), x.Views)).GroupBy(x => x.Key)
                    .Select(g => new StatRow(g.Key, g.Average(x => x.Views), g.Count()))
                    .OrderByDescending(x => x.AverageViews)];

            return new StatsDto(
                rows.Count,
                rows.Count > 0 ? new BestVideo(rows[0].Id, rows[0].Title, rows[0].Views) : null,
                Group(n => rows[n].Group),
                Group(n => rows[n].Format),
                [.. platforms.Select(x => new StatRow(x.Platform == Platform.YouTube ? "youTube" : "tikTok", x.Average, x.Count)).OrderByDescending(x => x.AverageViews)]);
        });
    }
}
