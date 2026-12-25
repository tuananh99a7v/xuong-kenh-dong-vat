using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Services;
using XuongKenh.Api.Services.Ai;

namespace XuongKenh.Api.Endpoints;

public static class ClaimsEndpoints
{
    public static void MapClaims(this RouteGroupBuilder api)
    {
        api.MapGet("/videos/{videoId:guid}/claims", async Task<Results<Ok<List<ClaimDto>>, NotFound>> (Guid videoId, AppDbContext db, CancellationToken ct) =>
        {
            var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == videoId, ct);
            if (video is null) return TypedResults.NotFound();

            var hashByScene = video.Scenes.ToDictionary(x => x.Id, x => Text.NarrationHash(x.Narration));
            var claims = await db.Claims.AsNoTracking().Where(x => x.VideoId == videoId).OrderBy(x => x.CreatedAt).ToListAsync(ct);
            return TypedResults.Ok(claims.Select(x => ClaimDto.From(x, isStale: hashByScene.GetValueOrDefault(x.SceneId) != x.NarrationHash)).ToList());
        });

        api.MapPost("/claims/{id:guid}/accept", async Task<Results<Ok<ClaimDto>, NotFound>> (Guid id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var claim = await db.Claims.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (claim is null) return TypedResults.NotFound();
            claim.AcceptedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);

            var video = await db.Videos.AsNoTracking().FirstAsync(x => x.Id == claim.VideoId, ct);
            var currentHash = video.Scenes.Where(x => x.Id == claim.SceneId).Select(x => Text.NarrationHash(x.Narration)).FirstOrDefault();
            return TypedResults.Ok(ClaimDto.From(claim, isStale: currentHash != claim.NarrationHash));
        });

        api.MapPut("/source-pages", async Task<Results<NoContent, ProblemHttpResult>> (SourcePageRequest request, SourceReader sourceReader, CancellationToken ct) =>
        {
            var url = Text.HttpUrl(request.Url);
            if (url.Length == 0) return TypedResults.Problem("Địa chỉ không hợp lệ", statusCode: StatusCodes.Status422UnprocessableEntity);
            await sourceReader.SavePastedAsync(url, request.Text, ct);
            return TypedResults.NoContent();
        });
    }
}
