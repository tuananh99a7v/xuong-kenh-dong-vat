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
            var settings = await EditState.EnsureSettingsAsync(db, id, ct);
            return TypedResults.Ok(await BuildEditDtoAsync(db, video, settings, ct));
        });

        group.MapPut("/edit/settings", async Task<Results<Ok<EditDto>, NotFound>> (Guid id, EditSettingsDto request, AppDbContext db, CancellationToken ct) =>
        {
            var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (video is null) return TypedResults.NotFound();
            var settings = await EditState.EnsureSettingsAsync(db, id, ct);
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

            var settings = await EditState.EnsureSettingsAsync(db, id, ct);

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
                    // Đúng như các trường khác của clip, tin theo người dùng gửi lên (nút "Đúng loài"
                    // đặt true, thêm/đổi clip mới ở giao diện luôn gửi false) — không có gì nhạy cảm cần
                    // máy chủ tự tính lại ở đây.
                    SpeciesOk = clip.SpeciesOk,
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
            var settings = await EditState.EnsureSettingsAsync(db, id, ct);
            var planned = await EditState.PlanScenesAsync(db, video, ct);
            var (results, _, _) = EditPlanner.Build(planned, settings.PauseMs);
            var timed = video.Scenes.Zip(results, (scene, r) => new TimedScene(scene.Narration, scene.OnScreenText, r.VoiceMs, r.Frames)).ToList();
            return TypedResults.Text(Subtitles.ToSrt(Subtitles.Build(timed)), "application/x-subrip; charset=utf-8");
        });
    }

    private static async Task<EditDto> BuildEditDtoAsync(AppDbContext db, Video video, EditSettings settings, CancellationToken ct)
    {
        var planned = await EditState.PlanScenesAsync(db, video, ct);
        var clipsBySceneRaw = await db.SceneClips.AsNoTracking()
            .Where(x => x.VideoId == video.Id).OrderBy(x => x.SortOrder).ToListAsync(ct);
        var clipsByScene = clipsBySceneRaw.GroupBy(x => x.SceneId).ToDictionary(g => g.Key,
            g => g.Select(x => new ClipDto(x.AssetId, x.InMs, x.DurationMs, x.Fit, x.FocusX, x.SpeciesOk)).ToList());

        var (results, totalMs, canRender) = EditPlanner.Build(planned, settings.PauseMs);
        var scenes = results.Select(x => new EditSceneDto(x.SceneId, x.VoiceMs, x.Frames, clipsByScene.GetValueOrDefault(x.SceneId, []), x.Problems)).ToList();
        return new EditDto(EditSettingsDto.From(settings), scenes, totalMs, canRender);
    }
}
