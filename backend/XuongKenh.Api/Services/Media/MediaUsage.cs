using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;

namespace XuongKenh.Api.Services.Media;

/// <summary>Tệp đang được một video dùng thì không xóa được. Một chỗ duy nhất: prompt 07
/// thêm bảng của mình (renders) vào đây.</summary>
public static class MediaUsage
{
    public static async Task<List<Guid>> VideosUsingAsync(AppDbContext db, Guid mediaId, CancellationToken ct)
    {
        var voice = db.VoiceTakes.Where(x => x.AssetId == mediaId).Select(x => x.VideoId);
        var clips = db.SceneClips.Where(x => x.AssetId == mediaId).Select(x => x.VideoId);
        var music = db.EditSettings.Where(x => x.MusicAssetId == mediaId).Select(x => x.VideoId);
        return await voice.Union(clips).Union(music).Distinct().ToListAsync(ct);
    }
}
