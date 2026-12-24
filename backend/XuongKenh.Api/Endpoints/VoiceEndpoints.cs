using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services;
using XuongKenh.Api.Services.Media;

namespace XuongKenh.Api.Endpoints;

public static class VoiceEndpoints
{
    public static void MapVoice(this RouteGroupBuilder api)
    {
        api.MapGet("/videos/{id:guid}/voice", async Task<Results<Ok<List<SceneVoiceDto>>, NotFound>> (Guid id, AppDbContext db, CancellationToken ct) =>
        {
            var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (video is null) return TypedResults.NotFound();

            var takes = await db.VoiceTakes.AsNoTracking().Include(x => x.Asset)
                .Where(x => x.VideoId == id).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
            var result = takes.GroupBy(x => x.SceneId).Select(g =>
            {
                var narration = video.Scenes.FirstOrDefault(x => x.Id == g.Key)?.Narration ?? "";
                return new SceneVoiceDto(g.Key, [.. g.Select(x => ToDto(x, narration))]);
            }).ToList();
            return TypedResults.Ok(result);
        });

        api.MapPost("/videos/{id:guid}/scenes/{sceneId:guid}/voice", async (
            Guid id, Guid sceneId, HttpRequest request, AppDbContext db, IMediaStore store, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            var video = await db.Videos.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (video is null) return Results.NotFound();
            if (video.Scenes.All(x => x.Id != sceneId)) return Results.NotFound();

            if (!request.HasFormContentType) return Results.BadRequest();
            var form = await request.ReadFormAsync(ct);
            var file = form.Files["file"];
            if (file is null) return Results.BadRequest();
            if (!Enum.TryParse<MediaOrigin>(form["origin"], ignoreCase: true, out var origin) || origin is not (MediaOrigin.Recording or MediaOrigin.Upload))
                return Results.BadRequest();
            var narration = form["narration"].ToString();

            var (asset, error) = await MediaUpload.SaveAsync(file, MediaKind.Audio, origin, store, clock, ct);
            if (error is not null) return error;
            var media = asset!;
            media.Title = $"Giọng cảnh {Text.Clip(narration, 40)}";
            db.MediaAssets.Add(media);

            var now = clock.GetUtcNow();
            await db.VoiceTakes.Where(x => x.VideoId == id && x.SceneId == sceneId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsSelected, false), ct);
            var take = new VoiceTake
            {
                Id = Guid.CreateVersion7(now),
                VideoId = id,
                SceneId = sceneId,
                AssetId = media.Id,
                NarrationHash = Text.NarrationHash(narration),
                IsSelected = true,
                CreatedAt = now,
            };
            db.VoiceTakes.Add(take);
            await db.SaveChangesAsync(ct);
            await queue.EnqueueAsync(ProcessMediaHandler.Type, new ProcessMediaPayload(media.Id), ct: ct);

            return Results.Accepted(value: MediaDto.From(media));
        });

        var takes = api.MapGroup("/voice");

        takes.MapPost("/{takeId:guid}/select", async Task<Results<Ok<VoiceTakeDto>, NotFound>> (Guid takeId, AppDbContext db, CancellationToken ct) =>
        {
            var take = await db.VoiceTakes.Include(x => x.Asset).FirstOrDefaultAsync(x => x.Id == takeId, ct);
            if (take is null) return TypedResults.NotFound();

            await db.VoiceTakes.Where(x => x.VideoId == take.VideoId && x.SceneId == take.SceneId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsSelected, false), ct);
            take.IsSelected = true;
            await db.SaveChangesAsync(ct);

            var narration = await db.Videos.AsNoTracking().Where(x => x.Id == take.VideoId)
                .Select(x => x.Scenes.FirstOrDefault(s => s.Id == take.SceneId)!.Narration).FirstOrDefaultAsync(ct) ?? "";
            return TypedResults.Ok(ToDto(take, narration));
        });

        takes.MapDelete("/{takeId:guid}", async Task<Results<NoContent, NotFound>> (Guid takeId, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var take = await db.VoiceTakes.FirstOrDefaultAsync(x => x.Id == takeId, ct);
            if (take is null) return TypedResults.NotFound();

            db.VoiceTakes.Remove(take);
            var asset = await db.MediaAssets.FirstOrDefaultAsync(x => x.Id == take.AssetId, ct);
            if (asset is not null) asset.DeletedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);

            if (take.IsSelected)
            {
                await VoiceSelection.ReselectAsync(db, take.VideoId, take.SceneId, ct);
                await db.SaveChangesAsync(ct);
            }
            return TypedResults.NoContent();
        });
    }

    private static VoiceTakeDto ToDto(VoiceTake take, string currentNarration) => new(
        take.Id, take.AssetId, take.Asset!.Origin, take.Asset.Status, take.Asset.DurationMs, take.IsSelected,
        IsStale: take.NarrationHash != Text.NarrationHash(currentNarration), take.CreatedAt);
}
