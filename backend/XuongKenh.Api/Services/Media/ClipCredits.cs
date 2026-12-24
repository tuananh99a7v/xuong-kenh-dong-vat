using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Media;

/// <summary>Ghi công của các clip đang dùng trong video, tính từ tác giả và giấy phép của media_assets.</summary>
public static class ClipCredits
{
    public static async Task<Dictionary<Guid, List<FootageCredit>>> LoadAsync(AppDbContext db, IReadOnlyList<Guid> videoIds, CancellationToken ct)
    {
        var rows = await db.SceneClips.AsNoTracking()
            .Where(x => videoIds.Contains(x.VideoId) && x.Asset!.SourceUrl != "")
            .Select(x => new { x.VideoId, x.Asset!.SourceUrl, x.Asset.Author, x.Asset.License })
            .ToListAsync(ct);
        return rows.GroupBy(x => x.VideoId).ToDictionary(
            g => g.Key,
            g => g.Select(x => new FootageCredit { Link = x.SourceUrl, Author = x.Author, License = x.License })
                .DistinctBy(x => x.Link).ToList());
    }

    public static async Task<List<FootageCredit>> LoadOneAsync(AppDbContext db, Guid videoId, CancellationToken ct) =>
        (await LoadAsync(db, [videoId], ct)).GetValueOrDefault(videoId, []);
}
