using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services;

namespace XuongKenh.Api.Endpoints;

public static class IdeaEndpoints
{
    public static void MapIdeas(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/ideas");

        // Ý của bạn và ý Claude tìm đứng trước, kho có sẵn đứng sau.
        group.MapGet("/", async (AppDbContext db, CancellationToken ct) =>
        {
            var ideas = await db.Ideas.AsNoTracking().ToListAsync(ct);
            return ideas.OrderBy(x => x.Origin == IdeaOrigin.Seed).ThenByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Select(IdeaDto.From);
        });

        group.MapPost("/", async (CreateIdeaRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var urls = (request.SourceUrls ?? []).Select(Text.HttpUrl).Where(x => x.Length > 0).Distinct();
            var idea = new Idea
            {
                Id = NewId(),
                Hook = request.Hook.Trim(),
                Animal = request.Animal.Trim(),
                Fact = request.Fact?.Trim() ?? "",
                Group = request.Group,
                Origin = IdeaOrigin.Me,
                IsChecked = true,
                CreatedAt = clock.GetUtcNow(),
                Sources = [.. urls.Select(x => new SourceRef { Name = new Uri(x).Host, Url = x })],
            };
            db.Ideas.Add(idea);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"/api/ideas/{idea.Id}", IdeaDto.From(idea));
        });

        group.MapPost("/{id}/check", async Task<Results<Ok<IdeaDto>, NotFound>> (string id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var idea = await db.Ideas.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (idea is null) return TypedResults.NotFound();

            idea.IsChecked = true;
            var videos = await db.Videos.Where(x => x.IdeaId == id && x.SourcesUnchecked).ToListAsync(ct);
            foreach (var video in videos)
            {
                video.SourcesUnchecked = false;
                video.UpdatedAt = clock.GetUtcNow();
            }
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(IdeaDto.From(idea));
        });

        // Kho có sẵn không xóa được, chỉ xóa ý tự thêm hoặc Claude tìm.
        group.MapDelete("/{id}", async Task<Results<NoContent, NotFound>> (string id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var idea = await db.Ideas.FirstOrDefaultAsync(x => x.Id == id && x.Origin != IdeaOrigin.Seed, ct);
            if (idea is null) return TypedResults.NotFound();
            idea.DeletedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
            return TypedResults.NoContent();
        });

        group.MapPost("/{id}/restore", async Task<Results<Ok<IdeaDto>, NotFound>> (string id, AppDbContext db, CancellationToken ct) =>
        {
            var idea = await db.Ideas.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (idea is null) return TypedResults.NotFound();
            idea.DeletedAt = null;
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(IdeaDto.From(idea));
        });

        api.MapGet("/scripts", async (ScheduleService schedule, CancellationToken ct) =>
            (await schedule.UnusedScripts().ToListAsync(ct)).Select(ScriptDto.From));

        api.MapGet("/scripts/ids", async (AppDbContext db, CancellationToken ct) =>
            await db.Scripts.AsNoTracking().OrderBy(x => x.SortOrder).Select(x => x.IdeaId).ToListAsync(ct));
    }

    public static string NewId() => "y-" + Guid.CreateVersion7().ToString("N");
}
