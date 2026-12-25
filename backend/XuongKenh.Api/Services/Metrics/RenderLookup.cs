using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Metrics;

/// <summary>Tìm đúng bản dựng của một lần đăng: có `Publication.RenderId` (đăng qua app) thì dùng thẳng,
/// không có (dán link tay) thì lấy bản dựng mới nhất trước giờ đăng. Dùng chung cho ranh giới cảnh
/// (prompt 19) và độ dài video để so sánh (prompt 20) — không bao giờ lấy từ `video.Scenes` hiện tại vì
/// kịch bản có thể đã sửa sau khi đăng.</summary>
public static class RenderLookup
{
    public static async Task<Domain.Render?> FindAsync(AppDbContext db, Guid videoId, Platform platform, DateTimeOffset? publishedAt, CancellationToken ct)
    {
        var publication = await db.Publications.AsNoTracking()
            .Where(x => x.VideoId == videoId && x.Platform == platform && x.Status == PublicationStatus.Published && x.RenderId != null)
            .OrderByDescending(x => x.UpdatedAt).FirstOrDefaultAsync(ct);

        if (publication?.RenderId is { } renderId)
            return await db.Renders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == renderId, ct);

        if (publishedAt is { } at)
            return await db.Renders.AsNoTracking().Where(x => x.VideoId == videoId && x.CreatedAt <= at)
                .OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(ct);

        return null;
    }

    /// <summary>Nạp sẵn mọi Publication/Render liên quan tới một nhóm video rồi tra trong bộ nhớ — tránh
    /// gọi FindAsync từng cặp (video, nền tảng) một khi so sánh hàng loạt video (prompt 20 ReportService),
    /// việc đó từng là N truy vấn tuần tự cho N video.</summary>
    public static async Task<RenderIndex> BuildIndexAsync(AppDbContext db, IReadOnlyCollection<Guid> videoIds, CancellationToken ct)
    {
        var byPublication = (await db.Publications.AsNoTracking()
                .Where(x => videoIds.Contains(x.VideoId) && x.Status == PublicationStatus.Published && x.RenderId != null)
                .OrderByDescending(x => x.UpdatedAt)
                .Select(x => new { x.VideoId, x.Platform, RenderId = x.RenderId!.Value })
                .ToListAsync(ct))
            .GroupBy(x => (x.VideoId, x.Platform))
            .ToDictionary(g => g.Key, g => g.First().RenderId);

        var renders = await db.Renders.AsNoTracking().Where(x => videoIds.Contains(x.VideoId)).ToListAsync(ct);
        var byId = renders.ToDictionary(x => x.Id);
        var latestByVideo = renders.GroupBy(x => x.VideoId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CreatedAt).ToList());

        return new RenderIndex(byPublication, byId, latestByVideo);
    }
}

/// <summary>Tra cứu không cần đợi, dùng cùng quy tắc như <see cref="RenderLookup.FindAsync"/>.</summary>
public class RenderIndex(
    Dictionary<(Guid VideoId, Platform Platform), Guid> byPublication,
    Dictionary<Guid, Domain.Render> byId,
    Dictionary<Guid, List<Domain.Render>> latestByVideo)
{
    public Domain.Render? Find(Guid videoId, Platform platform, DateTimeOffset? publishedAt)
    {
        if (byPublication.TryGetValue((videoId, platform), out var renderId) && byId.TryGetValue(renderId, out var render))
            return render;

        if (publishedAt is { } at && latestByVideo.TryGetValue(videoId, out var renders))
            return renders.FirstOrDefault(x => x.CreatedAt <= at);

        return null;
    }
}
