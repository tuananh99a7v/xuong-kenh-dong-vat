using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services;
using XuongKenh.Api.Services.Gbif;

namespace XuongKenh.Api.Endpoints;

public static class SpeciesEndpoints
{
    public static void MapSpecies(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/species");

        group.MapGet("/", async (string? q, AppDbContext db, CancellationToken ct) =>
        {
            var query = db.Species.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(q))
            {
                var needle = q.Trim();
                query = query.Where(x => EF.Functions.ILike(x.ViName, $"%{needle}%")
                    || EF.Functions.ILike(x.EnglishName, $"%{needle}%") || EF.Functions.ILike(x.ScientificName, $"%{needle}%"));
            }
            var species = await query.OrderBy(x => x.ViName).ToListAsync(ct);
            return species.Select(SpeciesDto.From);
        });

        group.MapPost("/", async Task<Results<Created<SpeciesDto>, Conflict<string>>> (
            SpeciesRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow();
            var species = new Species
            {
                Id = Guid.CreateVersion7(now),
                ViName = Text.Clip(request.ViName, 120),
                EnglishName = Text.Clip(request.EnglishName, 120),
                ScientificName = Text.Clip(request.ScientificName, 120),
                Lookalikes = [.. request.Lookalikes.Select(x => new Lookalike { Name = Text.Clip(x.Name, 120), HowToTell = Text.Clip(x.HowToTell, 500) })],
                CreatedAt = now,
            };
            db.Species.Add(species);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return TypedResults.Conflict("Đã có loài với tên khoa học này");
            }
            return TypedResults.Created($"/api/species/{species.Id}", SpeciesDto.From(species));
        });

        group.MapPut("/{id:guid}", async Task<Results<Ok<SpeciesDto>, NotFound, Conflict<string>>> (
            Guid id, SpeciesRequest request, AppDbContext db, CancellationToken ct) =>
        {
            var species = await db.Species.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (species is null) return TypedResults.NotFound();

            species.ViName = Text.Clip(request.ViName, 120);
            species.EnglishName = Text.Clip(request.EnglishName, 120);
            species.ScientificName = Text.Clip(request.ScientificName, 120);
            species.Lookalikes = [.. request.Lookalikes.Select(x => new Lookalike { Name = Text.Clip(x.Name, 120), HowToTell = Text.Clip(x.HowToTell, 500) })];
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return TypedResults.Conflict("Đã có loài với tên khoa học này");
            }
            return TypedResults.Ok(SpeciesDto.From(species));
        });

        group.MapPost("/{id:guid}/match", async Task<Results<Ok<SpeciesDto>, NotFound>> (
            Guid id, AppDbContext db, SpeciesMatcher matcher, TimeProvider clock, CancellationToken ct) =>
        {
            var species = await db.Species.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (species is null) return TypedResults.NotFound();

            var outcome = await matcher.MatchAsync(species.ScientificName, ct);
            if (outcome.Succeeded)
            {
                species.GbifKey = outcome.GbifKey;
                species.AcceptedName = outcome.AcceptedName;
                species.MatchType = outcome.MatchType;
                species.CheckedAt = clock.GetUtcNow();
                await db.SaveChangesAsync(ct);
            }
            return TypedResults.Ok(SpeciesDto.From(species));
        });
    }
}
