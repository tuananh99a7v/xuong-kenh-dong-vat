using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;

namespace XuongKenh.Api.Services.Media;

/// <summary>Tệp đang được một video dùng thì không xóa được. Một chỗ duy nhất: prompt 06, 07
/// thêm bảng của mình (scene_clips, renders) vào đây.</summary>
public static class MediaUsage
{
    public static async Task<List<Guid>> VideosUsingAsync(AppDbContext db, Guid mediaId, CancellationToken ct) =>
        await db.VoiceTakes.Where(x => x.AssetId == mediaId).Select(x => x.VideoId).Distinct().ToListAsync(ct);
}
