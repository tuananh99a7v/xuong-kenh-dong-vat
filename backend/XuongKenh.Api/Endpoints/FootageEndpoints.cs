using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services.Footage;

namespace XuongKenh.Api.Endpoints;

public static class FootageEndpoints
{
    public static void MapFootage(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/footage");

        group.MapGet("/providers", (FootageProviderRegistry registry) =>
            registry.All.Select(p => new FootageProviderStatus(p.Name, p.IsEnabled)).OrderBy(x => x.Provider));

        group.MapGet("/search", SearchAsync);
        group.MapPost("/import", ImportAsync);
    }

    private static async Task<IResult> SearchAsync(
        string provider, string q, string? orientation, int? page, FootageProviderRegistry registry, AppDbContext db, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(q)) return Results.BadRequest();
        var found = registry.Find(provider);
        if (found is null) return Results.NotFound();
        if (!found.IsEnabled) return Results.Problem($"Kho {found.Name} chưa có khóa", statusCode: StatusCodes.Status503ServiceUnavailable);

        var query = new FootageQuery(q, orientation, page ?? 1);
        var key = FootageSearchCache.Key(found.Name, query);
        try
        {
            var items = await FootageSearchCache.ExecuteAsync(db, found.Name, key, () => found.FetchAsync(query, ct), ct);
            var ids = items.Select(x => x.ExternalId).ToList();
            var owned = await db.MediaAssets.AsNoTracking().Where(x => x.ExternalId != null && ids.Contains(x.ExternalId))
                .Select(x => x.ExternalId!).ToHashSetAsync(ct);
            return Results.Ok(items.Select(x => FootageResult.From(found.Name, x, owned.Contains(x.ExternalId))));
        }
        catch (FootageRateLimitException ex)
        {
            return Results.Problem(
                detail: ex.ResetAt is { } reset ? $"{ex.Message}, thử lại sau {reset:HH:mm}" : ex.Message,
                statusCode: StatusCodes.Status429TooManyRequests);
        }
        catch (FootageProviderException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static async Task<Results<Ok<MediaDto>, Accepted<MediaDto>, NotFound, ProblemHttpResult>> ImportAsync(
        ImportFootageRequest request, FootageProviderRegistry registry, AppDbContext db, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        var found = registry.Find(request.Provider);
        if (found is null) return TypedResults.NotFound();
        if (!Enum.TryParse<MediaOrigin>(request.Provider, ignoreCase: true, out var origin)) return TypedResults.NotFound();

        // Đã lấy rồi thì trả tệp cũ, không tải lại.
        var existing = await db.MediaAssets.FirstOrDefaultAsync(x => x.Origin == origin && x.ExternalId == request.ExternalId, ct);
        if (existing is not null) return TypedResults.Ok(MediaDto.From(existing));

        FootageResolved? resolved;
        try
        {
            resolved = await found.ResolveAsync(request.ExternalId, ct);
        }
        catch (Refit.ApiException)
        {
            return TypedResults.Problem($"Không hỏi lại được kho {found.Name}, bạn thử lại sau nhé", statusCode: StatusCodes.Status502BadGateway);
        }
        if (resolved is null) return TypedResults.NotFound();

        var now = clock.GetUtcNow();
        var media = new MediaAsset
        {
            Id = Guid.CreateVersion7(now),
            Kind = resolved.IsImage ? MediaKind.Image : MediaKind.Video,
            Origin = origin,
            Status = MediaStatus.Processing,
            Title = resolved.Title,
            Author = resolved.Author,
            AuthorUrl = resolved.AuthorUrl,
            License = resolved.License,
            LicenseUrl = resolved.LicenseUrl,
            SourceUrl = resolved.SourceUrl,
            ExternalId = request.ExternalId,
            CreatedAt = now,
        };
        db.MediaAssets.Add(media);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Hai lần bấm cùng lúc: dòng kia đã thắng, trả về đúng dòng đó thay vì báo lỗi.
            var already = await db.MediaAssets.AsNoTracking().FirstAsync(x => x.Origin == origin && x.ExternalId == request.ExternalId, ct);
            return TypedResults.Ok(MediaDto.From(already));
        }

        await queue.EnqueueAsync(ImportFootageHandler.Type, new ImportFootagePayload(media.Id, resolved.DownloadUrl), ct: ct);
        return TypedResults.Accepted((string?)null, MediaDto.From(media));
    }
}
