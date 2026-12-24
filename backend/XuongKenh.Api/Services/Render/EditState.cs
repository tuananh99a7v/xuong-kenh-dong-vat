using Microsoft.EntityFrameworkCore;
using Npgsql;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Render;

/// <summary>Đọc thiết lập dựng và dựng danh sách PlanScene cho EditPlanner. Dùng chung giữa màn Dựng (prompt 06)
/// và xuất MP4 (prompt 07) để cả hai luôn tính ra cùng một số khung cho cùng một video.</summary>
public static class EditState
{
    public static async Task<EditSettings> EnsureSettingsAsync(AppDbContext db, Guid videoId, CancellationToken ct)
    {
        var settings = await db.EditSettings.FirstOrDefaultAsync(x => x.VideoId == videoId, ct);
        if (settings is not null) return settings;
        settings = new EditSettings { VideoId = videoId };
        db.EditSettings.Add(settings);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Hai cảnh của cùng video mở màn Dựng/lưu clip cùng lúc đều thấy chưa có dòng edit_settings và
            // cùng tạo mới: dòng kia đã thắng, bỏ dòng mình vừa thêm rồi đọc lại dòng đã có.
            db.EditSettings.Remove(settings);
            settings = await db.EditSettings.FirstAsync(x => x.VideoId == videoId, ct);
        }
        return settings;
    }

    public static async Task<List<PlanScene>> PlanScenesAsync(AppDbContext db, Video video, CancellationToken ct)
    {
        var takes = await db.VoiceTakes.AsNoTracking().Include(x => x.Asset)
            .Where(x => x.VideoId == video.Id && x.IsSelected).ToListAsync(ct);
        var takeByScene = takes.ToDictionary(x => x.SceneId);

        var clips = await db.SceneClips.AsNoTracking().Include(x => x.Asset)
            .Where(x => x.VideoId == video.Id).OrderBy(x => x.SortOrder).ToListAsync(ct);
        var clipsByScene = clips.GroupBy(x => x.SceneId).ToDictionary(g => g.Key, g => g.ToList());

        List<PlanScene> planned = [];
        foreach (var scene in video.Scenes)
        {
            var take = takeByScene.GetValueOrDefault(scene.Id);
            var sceneClips = clipsByScene.GetValueOrDefault(scene.Id, []);
            planned.Add(new PlanScene(
                scene.Id, scene.Narration,
                take?.Asset?.DurationMs, take?.Asset?.Status,
                take is not null && take.NarrationHash != Services.Text.NarrationHash(scene.Narration),
                [.. sceneClips.Select(c => new PlanClip(c.InMs, c.DurationMs, c.Asset!.Kind, c.Asset.Status, c.Asset.DurationMs, c.Asset.License))]));
        }
        return planned;
    }
}
