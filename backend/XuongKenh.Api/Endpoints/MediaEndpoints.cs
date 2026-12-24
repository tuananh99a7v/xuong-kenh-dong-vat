using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services.Media;

namespace XuongKenh.Api.Endpoints;

public static class MediaEndpoints
{
    private const long MaxBytes = 500L * 1024 * 1024;

    public static void MapMedia(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/media");

        group.MapGet("/", async (MediaKind? kind, string? q, Guid? before, AppDbContext db, CancellationToken ct) =>
        {
            var query = db.MediaAssets.AsNoTracking().AsQueryable();
            if (kind is { } k) query = query.Where(x => x.Kind == k);
            if (!string.IsNullOrWhiteSpace(q)) query = query.Where(x => EF.Functions.ILike(x.Title, $"%{q}%"));
            if (before is { } cursor)
            {
                var cursorCreatedAt = await db.MediaAssets.AsNoTracking().Where(x => x.Id == cursor).Select(x => x.CreatedAt).FirstOrDefaultAsync(ct);
                query = query.Where(x => x.CreatedAt < cursorCreatedAt);
            }
            var media = await query.OrderByDescending(x => x.CreatedAt).Take(40).ToListAsync(ct);
            return media.Select(MediaDto.From);
        });

        group.MapGet("/{id:guid}", async Task<Results<Ok<MediaDto>, NotFound>> (Guid id, AppDbContext db, CancellationToken ct) =>
            await db.MediaAssets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) is { } media
                ? TypedResults.Ok(MediaDto.From(media))
                : TypedResults.NotFound());

        group.MapPost("/", UploadAsync).AddEndpointFilter(async (context, next) =>
        {
            var feature = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (feature is { IsReadOnly: false }) feature.MaxRequestBodySize = MaxBytes + 2_000_000;
            return await next(context);
        });

        group.MapPatch("/{id:guid}", async Task<Results<Ok<MediaDto>, NotFound>> (Guid id, MediaPatchRequest request, AppDbContext db, CancellationToken ct) =>
        {
            var media = await db.MediaAssets.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (media is null) return TypedResults.NotFound();
            if (request.Title is not null) media.Title = request.Title.Trim();
            if (request.Author is not null) media.Author = request.Author.Trim();
            if (request.AuthorUrl is not null) media.AuthorUrl = request.AuthorUrl.Trim();
            if (request.License is not null) media.License = request.License.Trim();
            if (request.LicenseUrl is not null) media.LicenseUrl = request.LicenseUrl.Trim();
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(MediaDto.From(media));
        });

        // 409 kèm danh sách video đang dùng. MediaUsage là một chỗ duy nhất để prompt 05, 06, 07 thêm bảng của mình.
        group.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound, Conflict<List<Guid>>>> (Guid id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var media = await db.MediaAssets.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (media is null) return TypedResults.NotFound();
            var usedBy = await MediaUsage.VideosUsingAsync(db, id, ct);
            if (usedBy.Count > 0) return TypedResults.Conflict(usedBy);
            media.DeletedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
            return TypedResults.NoContent();
        });

        group.MapPost("/{id:guid}/restore", async Task<Results<Ok<MediaDto>, NotFound>> (Guid id, AppDbContext db, CancellationToken ct) =>
        {
            await db.MediaAssets.IgnoreQueryFilters().Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.DeletedAt, (DateTimeOffset?)null), ct);
            var media = await db.MediaAssets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            return media is null ? TypedResults.NotFound() : TypedResults.Ok(MediaDto.From(media));
        });

        group.MapGet("/{id:guid}/content", async (Guid id, string? variant, AppDbContext db, IMediaStore store, HttpContext http, CancellationToken ct) =>
        {
            var media = await db.MediaAssets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (media is null) return Results.NotFound();

            var which = variant ?? "original";
            var (relativePath, contentType) = which switch
            {
                "preview" => (media.PreviewPath, "video/mp4"),
                "thumb" => (media.ThumbPath, "image/jpeg"),
                _ => (media.FilePath, string.IsNullOrEmpty(media.ContentType) ? "application/octet-stream" : media.ContentType),
            };
            if (string.IsNullOrEmpty(relativePath)) return Results.NotFound();

            http.Response.Headers["X-Content-Type-Options"] = "nosniff";
            var tag = new EntityTagHeaderValue($"\"{media.Id:N}-{which}\"");
            return Results.File(store.Resolve(relativePath), contentType, enableRangeProcessing: true, entityTag: tag);
        });
    }

    private static async Task<IResult> UploadAsync(HttpRequest request, AppDbContext db, IMediaStore store, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        if (!request.HasFormContentType) return Results.BadRequest();
        var form = await request.ReadFormAsync(new FormOptions { MultipartBodyLengthLimit = MaxBytes + 2_000_000 }, ct);
        var file = form.Files["file"];
        if (file is null) return Results.BadRequest();
        if (!Enum.TryParse<MediaKind>(form["kind"], ignoreCase: true, out var kind)) return Results.BadRequest();

        var (asset, error) = await MediaUpload.SaveAsync(file, kind, MediaOrigin.Upload, store, clock, ct);
        if (error is not null) return error;
        var media = asset!;
        media.Title = string.IsNullOrWhiteSpace(form["title"]) ? media.Title : form["title"].ToString().Trim();
        media.Author = form["author"].ToString().Trim();
        media.AuthorUrl = form["authorUrl"].ToString().Trim();
        media.License = form["license"].ToString().Trim();
        media.LicenseUrl = form["licenseUrl"].ToString().Trim();
        media.SourceUrl = form["sourceUrl"].ToString().Trim();

        db.MediaAssets.Add(media);
        await db.SaveChangesAsync(ct);
        await queue.EnqueueAsync(ProcessMediaHandler.Type, new ProcessMediaPayload(media.Id), ct: ct);

        return Results.Accepted(value: MediaDto.From(media));
    }
}
