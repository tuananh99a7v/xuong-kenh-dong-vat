using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Render;

/// <param name="RelativePath">Đường dẫn tương đối trong kho, bộ xử lý tự Resolve khi cần, không đọc lại database.</param>
public record RenderClipInput(string RelativePath, bool IsImage, int InMs, int? DurationMs, ClipFit Fit, double FocusX, int Frames);

public record RenderSceneInput(Guid SceneId, string Narration, string OnScreenText, int Frames, int VoiceMs, string? VoiceRelativePath, List<RenderClipInput> Clips);

/// <summary>Bản chụp mọi thứ ảnh hưởng tới hình và tiếng của một lần dựng. Bộ xử lý RenderVideo chỉ đọc
/// bản chụp này, không đọc lại video, để sửa kịch bản giữa chừng không làm lẫn.</summary>
public record RenderInputs(
    RenderProfile Profile,
    List<RenderSceneInput> Scenes,
    int PauseMs,
    bool ShowSubtitles,
    bool ShowOnScreenText,
    string? MusicRelativePath,
    double MusicDb);

public record RenderPlan(RenderInputs Inputs, List<EditSceneResult> Results, int TotalMs, bool CanRender);

public static class RenderInputBuilder
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<RenderPlan> BuildAsync(AppDbContext db, Video video, EditSettings settings, RenderProfile profile, CancellationToken ct)
    {
        var planned = await EditState.PlanScenesAsync(db, video, ct);
        var (results, totalMs, canRender) = EditPlanner.Build(planned, settings.PauseMs);

        var clipsBySceneRaw = await db.SceneClips.AsNoTracking().Include(x => x.Asset)
            .Where(x => x.VideoId == video.Id).OrderBy(x => x.SortOrder).ToListAsync(ct);
        var clipsByScene = clipsBySceneRaw.GroupBy(x => x.SceneId).ToDictionary(g => g.Key, g => g.ToList());

        var voicesBySceneRaw = await db.VoiceTakes.AsNoTracking().Include(x => x.Asset)
            .Where(x => x.VideoId == video.Id && x.IsSelected).ToListAsync(ct);
        var voiceByScene = voicesBySceneRaw.ToDictionary(x => x.SceneId);

        var musicPath = settings.MusicAssetId is { } musicId
            ? await db.MediaAssets.AsNoTracking().Where(x => x.Id == musicId).Select(x => x.FilePath).FirstOrDefaultAsync(ct)
            : null;

        List<RenderSceneInput> scenes = [];
        for (var i = 0; i < video.Scenes.Count; i++)
        {
            var scene = video.Scenes[i];
            var result = results[i];
            var sceneClips = clipsByScene.GetValueOrDefault(scene.Id, []);
            var clipFrames = EditPlanner.ClipFrames(result.Frames, [.. sceneClips.Select(c => c.DurationMs)]);
            var clips = sceneClips.Zip(clipFrames, (c, frames) =>
                new RenderClipInput(c.Asset!.FilePath, c.Asset.Kind == MediaKind.Image, c.InMs, c.DurationMs, c.Fit, c.FocusX, frames)).ToList();
            var voicePath = voiceByScene.GetValueOrDefault(scene.Id)?.Asset?.FilePath;
            scenes.Add(new RenderSceneInput(scene.Id, scene.Narration, scene.OnScreenText, result.Frames, result.VoiceMs, voicePath, clips));
        }

        var inputs = new RenderInputs(profile, scenes, settings.PauseMs, settings.ShowSubtitles, settings.ShowOnScreenText, musicPath, settings.MusicDb);
        return new RenderPlan(inputs, results, totalMs, canRender);
    }

    public static string Hash(RenderInputs inputs) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(inputs, Json))));
}
