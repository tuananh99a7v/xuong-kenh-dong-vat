using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services.Metrics;

namespace XuongKenh.Api.Endpoints;

/// <summary>Số liệu từng video (prompt 19): tự động cho YouTube qua SyncMetrics, nhập tay cho TikTok.
/// MetricsWriter là chỗ duy nhất ghi, các endpoint này chỉ đọc hoặc chuyển tiếp số nhập tay.</summary>
public static class MetricsEndpoints
{
    public static void MapMetrics(this RouteGroupBuilder api)
    {
        api.MapGet("/videos/{videoId:guid}/metrics", GetAsync);
        api.MapPost("/videos/{videoId:guid}/metrics", PostManualAsync);
        api.MapPost("/metrics/sync", SyncAsync).RequireAuthorization("Owner");
    }

    private static async Task<Results<Ok<List<PlatformMetricsDto>>, NotFound>> GetAsync(Guid videoId, AppDbContext db, CancellationToken ct)
    {
        var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == videoId, ct);
        if (video is null) return TypedResults.NotFound();

        var posts = await db.VideoPosts.AsNoTracking().Where(x => x.VideoId == videoId).ToListAsync(ct);
        var result = new List<PlatformMetricsDto>();
        foreach (var post in posts.OrderBy(x => x.Platform))
        {
            var points = await db.MetricSnapshots.AsNoTracking()
                .Where(x => x.VideoId == videoId && x.Platform == post.Platform).OrderBy(x => x.CapturedAt).ToListAsync(ct);
            var retention = await db.RetentionCurves.AsNoTracking()
                .FirstOrDefaultAsync(x => x.VideoId == videoId && x.Platform == post.Platform, ct);
            var boundaries = await SceneBoundariesAsync(db, videoId, post, ct);
            result.Add(new PlatformMetricsDto(post.Platform, post.PublishedAt,
                [.. points.Select(MetricPointDto.From)], retention?.Points ?? [], boundaries));
        }
        return TypedResults.Ok(result);
    }

    private static async Task<Results<NoContent, NotFound>> PostManualAsync(
        Guid videoId, ManualMetricRequest request, AppDbContext db, MetricsWriter writer, TimeProvider clock, CancellationToken ct)
    {
        var post = await db.VideoPosts.FirstOrDefaultAsync(x => x.VideoId == videoId && x.Platform == request.Platform, ct);
        if (post is null) return TypedResults.NotFound();
        if (post.PublishedAt is null) post.PublishedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);

        var values = new MetricValues(request.Views, Likes: request.Likes, AverageViewPercentage: request.Retention, NewFollowers: request.NewFollowers);
        await writer.RecordAsync(videoId, request.Platform, values, isManual: true, ct);
        return TypedResults.NoContent();
    }

    private static async Task<Accepted<JobDto>> SyncAsync(JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var job = await queue.EnqueueAsync(SyncMetricsHandler.Type, new { }, dedupeKey: $"SyncMetrics:manual:{now:yyyyMMddHHmm}",
            maxAttempts: SyncMetricsHandler.MaxAttempts, ct: ct);
        return TypedResults.Accepted((string?)null, JobDto.From(job));
    }

    /// <summary>Ưu tiên bản dựng đã đăng thật (Publication.RenderId); dán link tay thì lấy bản cuối mới nhất
    /// trước giờ đăng (tự kiểm tra mục 5) — không bao giờ lấy cảnh từ video.Scenes hiện tại vì kịch bản có
    /// thể đã sửa sau khi đăng.</summary>
    private static async Task<List<SceneBoundaryDto>> SceneBoundariesAsync(AppDbContext db, Guid videoId, VideoPost post, CancellationToken ct)
    {
        var publication = await db.Publications.AsNoTracking()
            .Where(x => x.VideoId == videoId && x.Platform == post.Platform && x.Status == PublicationStatus.Published && x.RenderId != null)
            .OrderByDescending(x => x.UpdatedAt).FirstOrDefaultAsync(ct);

        Render? render = publication?.RenderId is { } renderId
            ? await db.Renders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == renderId, ct)
            : null;

        if (render is null && post.PublishedAt is { } publishedAt)
            render = await db.Renders.AsNoTracking().Where(x => x.VideoId == videoId && x.CreatedAt <= publishedAt)
                .OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(ct);

        if (render is null || render.Scenes.Count == 0) return [];
        var total = render.Scenes.Sum(x => x.Frames);
        if (total <= 0) return [];

        var cumulative = 0;
        var boundaries = new List<SceneBoundaryDto>();
        foreach (var scene in render.Scenes)
        {
            var start = (double)cumulative / total;
            cumulative += scene.Frames;
            boundaries.Add(new SceneBoundaryDto(scene.SceneId, start, (double)cumulative / total));
        }
        return boundaries;
    }
}
