using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Media;

/// <summary>Xóa lần đang chọn, hoặc lần vừa thu bị Failed, thì chọn lần sẵn sàng gần nhất còn lại.</summary>
public static class VoiceSelection
{
    public static async Task ReselectAsync(AppDbContext db, Guid videoId, Guid sceneId, CancellationToken ct)
    {
        var candidate = await db.VoiceTakes
            .Where(x => x.VideoId == videoId && x.SceneId == sceneId && x.Asset!.Status == MediaStatus.Ready)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (candidate is not null) candidate.IsSelected = true;
    }
}
