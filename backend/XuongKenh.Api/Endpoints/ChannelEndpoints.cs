using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Endpoints;

public static class ChannelEndpoints
{
    public static void MapChannel(this RouteGroupBuilder api)
    {
        api.MapGet("/channels", async (AppDbContext db, CancellationToken ct) =>
            await db.Channels.AsNoTracking().OrderBy(x => x.CreatedAt).Select(x => ChannelDto.From(x)).ToListAsync(ct));

        api.MapPut("/channels/{id:guid}", async Task<Results<Ok<ChannelDto>, NotFound>> (Guid id, ChannelDto request, AppDbContext db, CancellationToken ct) =>
        {
            var channel = await db.Channels.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (channel is null) return TypedResults.NotFound();

            channel.Name = request.Name.Trim();
            channel.Angle = request.Angle.Trim();
            channel.PostDays = [.. request.PostDays.Where(x => x is >= 0 and <= 6).Distinct()];
            channel.PostTime = request.PostTime;
            channel.Pace = request.Pace;
            channel.TtsVoice = request.TtsVoice.Trim();
            channel.TtsRate = request.TtsRate;
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(ChannelDto.From(channel));
        });

        // Lượt xem của một video là tổng trên các nền tảng đã đăng.
        api.MapGet("/stats", async (Guid? channelId, AppDbContext db, CancellationToken ct) =>
        {
            var videos = db.Videos.AsNoTracking().Where(x => channelId == null || x.ChannelId == channelId);
            var rows = await videos
                .Select(x => new { x.Id, x.Title, x.Group, x.Format, Views = x.Posts.Sum(p => p.Views ?? 0) })
                .Where(x => x.Views > 0)
                .OrderByDescending(x => x.Views).ThenBy(x => x.Id)
                .ToListAsync(ct);
            var platforms = await videos.SelectMany(x => x.Posts).Where(x => x.Views > 0)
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
