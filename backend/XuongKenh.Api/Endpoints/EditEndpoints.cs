using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Render;

namespace XuongKenh.Api.Endpoints;

public static class EditEndpoints
{
    public static void MapEdit(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/videos/{id:guid}");

        group.MapGet("/edit", async Task<Results<Ok<EditDto>, NotFound>> (Guid id, AppDbContext db, CancellationToken ct) =>
        {
            var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (video is null) return TypedResults.NotFound();
            var settings = await EnsureSettingsAsync(db, id, ct);
            return TypedResults.Ok(await BuildEditDtoAsync(db, video, settings, ct));
        });

        group.MapPut("/edit/settings", async Task<Results<Ok<EditDto>, NotFound>> (Guid id, EditSettingsDto request, AppDbContext db, CancellationToken ct) =>
        {
            var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (video is null) return TypedResults.NotFound();
            var settings = await EnsureSettingsAsync(db, id, ct);
            settings.PauseMs = request.PauseMs;
            settings.ShowSubtitles = request.ShowSubtitles;
            settings.ShowOnScreenText = request.ShowOnScreenText;
            settings.MusicAssetId = request.MusicAssetId;
            settings.MusicDb = request.MusicDb;
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(await BuildEditDtoAsync(db, video, settings, ct));
        });

        group.MapPut("/scenes/{sceneId:guid}/clips", async Task<Results<Ok<EditDto>, NotFound, BadRequest<string>>> (
            Guid id, Guid sceneId, List<ClipDto> request, AppDbContext db, CancellationToken ct) =>
        {
            var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (video is null) return TypedResults.NotFound();
            if (video.Scenes.All(x => x.Id != sceneId)) return TypedResults.NotFound();

            if (!EditPlanner.ValidClipOrder([.. request.Select(x => x.DurationMs)]))
                return TypedResults.BadRequest("Chỉ cảnh cuối mới được để trống độ dài, và chỉ một cảnh như vậy");

            var assetIds = request.Select(x => x.AssetId).Distinct().ToList();
            var knownAssets = await db.MediaAssets.AsNoTracking().Where(x => assetIds.Contains(x.Id)).Select(x => x.Id).ToHashSetAsync(ct);
            if (knownAssets.Count != assetIds.Count) return TypedResults.BadRequest("Có clip không thấy tệp trong kho");

            var settings = await EnsureSettingsAsync(db, id, ct);

            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.SceneClips.Where(x => x.VideoId == id && x.SceneId == sceneId).ExecuteDeleteAsync(ct);
            var now = DateTimeOffset.UtcNow;
            for (var i = 0; i < request.Count; i++)
            {
                var clip = request[i];
                db.SceneClips.Add(new SceneClip
                {
                    Id = Guid.CreateVersion7(now),
                    VideoId = id,
                    SceneId = sceneId,
                    SortOrder = i,
                    AssetId = clip.AssetId,
                    InMs = clip.InMs,
                    DurationMs = clip.DurationMs,
                    Fit = clip.Fit,
                    FocusX = clip.FocusX,
                    SpeciesOk = false,
                });
            }
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return TypedResults.Ok(await BuildEditDtoAsync(db, video, settings, ct));
        });

        group.MapGet("/subtitles.srt", async Task<Results<ContentHttpResult, NotFound>> (Guid id, AppDbContext db, CancellationToken ct) =>
        {
            var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (video is null) return TypedResults.NotFound();
            var settings = await EnsureSettingsAsync(db, id, ct);
            var planned = await PlanScenesAsync(db, video, ct);
            var (results, _, _) = EditPlanner.Build(planned, settings.PauseMs);
            var timed = video.Scenes.Zip(results, (scene, r) => new TimedScene(scene.Narration, scene.OnScreenText, r.VoiceMs, r.Frames)).ToList();
            return TypedResults.Text(Subtitles.ToSrt(Subtitles.Build(timed)), "application/x-subrip; charset=utf-8");
        });
    }

    private static async Task<EditSettings> EnsureSettingsAsync(AppDbContext db, Guid videoId, CancellationToken ct)
    {
        var settings = await db.EditSettings.FirstOrDefaultAsync(x => x.VideoId == videoId, ct);
        if (settings is not null) return settings;
        settings = new EditSettings { VideoId = videoId };
        db.EditSettings.Add(settings);
        await db.SaveChangesAsync(ct);
        return settings;
    }

    private static async Task<EditDto> BuildEditDtoAsync(AppDbContext db, Video video, EditSettings settings, CancellationToken ct)
    {
        var planned = await PlanScenesAsync(db, video, ct);
        var clipsBySceneRaw = await db.SceneClips.AsNoTracking()
            .Where(x => x.VideoId == video.Id).OrderBy(x => x.SortOrder).ToListAsync(ct);
        var clipsByScene = clipsBySceneRaw.GroupBy(x => x.SceneId).ToDictionary(g => g.Key,
            g => g.Select(x => new ClipDto(x.AssetId, x.InMs, x.DurationMs, x.Fit, x.FocusX, x.SpeciesOk)).ToList());

        var (results, totalMs, canRender) = EditPlanner.Build(planned, settings.PauseMs);
        var scenes = results.Select(x => new EditSceneDto(x.SceneId, x.VoiceMs, x.Frames, clipsByScene.GetValueOrDefault(x.SceneId, []), x.Problems)).ToList();
        return new EditDto(EditSettingsDto.From(settings), scenes, totalMs, canRender);
    }

    private static async Task<List<PlanScene>> PlanScenesAsync(AppDbContext db, Video video, CancellationToken ct)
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
