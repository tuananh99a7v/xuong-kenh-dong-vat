using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services;
using XuongKenh.Api.Services.Platforms;
using XuongKenh.Api.Services.Render;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Api.Endpoints;

public static class PublicationsEndpoints
{
    /// <summary>Loại việc của một lần đăng: không cho /api/jobs/{id}/cancel|retry đụng vào (docs/14 mục 8),
    /// vì sẽ vượt qua ux_publications_active và nghiệp vụ hủy/đăng lại riêng của publications.</summary>
    public static readonly string[] PublicationJobTypes = ["PublishYouTube", "PublishTikTok", "CheckPublication"];

    public static void MapPublications(this RouteGroupBuilder api)
    {
        api.MapGet("/videos/{videoId:guid}/publications", async (Guid videoId, AppDbContext db, CancellationToken ct) =>
            await ToDtosAsync(db, await db.Publications.AsNoTracking().Where(x => x.VideoId == videoId)
                .OrderByDescending(x => x.CreatedAt).ToListAsync(ct), ct));

        api.MapPost("/videos/{videoId:guid}/publications", async Task<Results<Accepted<PublicationDto>, NotFound, Conflict<string>, ProblemHttpResult>> (
            Guid videoId, PublishRequest request, AppDbContext db, JobQueue queue, TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == videoId, ct);
            if (video is null) return TypedResults.NotFound();

            // "loai" có loài gắn vào video thì tự tính theo clip đã xác nhận (prompt 16 mục 7), không tin
            // riêng doneChecks cho mục này nữa — không thì tự đăng được dù còn clip chưa xác nhận đúng loài.
            // "sai" có video đã kiểm chứng lần nào thì tự tính theo claims (prompt 18 mục 10), cùng lý do.
            var hasClaims = await db.Claims.AsNoTracking().AnyAsync(x => x.VideoId == videoId, ct);
            var requiredChecks = Catalog.PrePublishChecks.Where(x => (x != "loai" || video.SpeciesId is null) && (x != "sai" || !hasClaims));
            var missingChecks = requiredChecks.Except(video.DoneChecks).ToList();
            if (missingChecks.Count > 0)
                return TypedResults.Problem("Chưa tích hết danh sách kiểm tra trước khi đăng", statusCode: StatusCodes.Status422UnprocessableEntity);
            if (video.SpeciesId is not null)
            {
                var clipFlags = await db.SceneClips.AsNoTracking().Where(x => x.VideoId == videoId).Select(x => x.SpeciesOk).ToListAsync(ct);
                if (clipFlags.Count == 0 || clipFlags.Any(ok => !ok))
                    return TypedResults.Problem("Còn clip chưa xác nhận đúng loài ở màn Dựng", statusCode: StatusCodes.Status422UnprocessableEntity);
            }
            if (hasClaims)
            {
                var hashByScene = video.Scenes.ToDictionary(x => x.Id, x => Text.NarrationHash(x.Narration));
                var claims = await db.Claims.AsNoTracking().Where(x => x.VideoId == videoId).ToListAsync(ct);
                var notOk = claims.Any(x => hashByScene.GetValueOrDefault(x.SceneId) != x.NarrationHash
                    || (x.AcceptedAt is null && !(x.Verdict == Verdict.Supported && x.QuoteFound == true)));
                if (notOk)
                    return TypedResults.Problem("Còn câu khẳng định chưa có bằng chứng hay chưa chấp nhận ở màn Kịch bản", statusCode: StatusCodes.Status422UnprocessableEntity);
            }

            var render = await db.Renders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.RenderId && x.VideoId == videoId, ct);
            if (render is null || render.Profile != RenderProfile.Final || render.AssetId is null)
                return TypedResults.Problem("Chưa có bản cuối để đăng, xuất ở màn Dựng trước đã", statusCode: StatusCodes.Status422UnprocessableEntity);

            var settings = await EditState.EnsureSettingsAsync(db, videoId, ct);
            var plan = await RenderInputBuilder.BuildAsync(db, video, settings, RenderProfile.Final, ct);
            if (render.InputHash != RenderInputBuilder.Hash(plan.Inputs))
                return TypedResults.Problem("Kịch bản hay clip đã đổi sau lần xuất này, xuất lại bản cuối trước đã", statusCode: StatusCodes.Status422UnprocessableEntity);

            if (Encoding.UTF8.GetByteCount(request.Description) > 5000)
                return TypedResults.Problem("Mô tả dài quá 5.000 byte", statusCode: StatusCodes.Status422UnprocessableEntity);
            if (request.Title.Contains('<') || request.Title.Contains('>') || request.Description.Contains('<') || request.Description.Contains('>'))
                return TypedResults.Problem("Tiêu đề và mô tả không được chứa dấu < hay >", statusCode: StatusCodes.Status422UnprocessableEntity);

            var now = clock.GetUtcNow();
            if (request.Mode == PublishMode.Now && request.PublishAt is not null)
                return TypedResults.Problem("Đăng ngay thì không cần giờ hẹn", statusCode: StatusCodes.Status422UnprocessableEntity);
            if (request.Mode == PublishMode.Schedule && (request.PublishAt is not { } at || at - now < TimeSpan.FromMinutes(15)))
                return TypedResults.Problem("Giờ hẹn phải sau ít nhất 15 phút nữa", statusCode: StatusCodes.Status422UnprocessableEntity);

            var account = await db.ConnectedAccounts.AsNoTracking()
                .FirstOrDefaultAsync(x => x.ChannelId == video.ChannelId && x.Platform == request.Platform, ct);
            if (account is null || account.Status != AccountStatus.Active)
                return TypedResults.Problem("Chưa nối tài khoản YouTube cho kênh này, hoặc cần nối lại", statusCode: StatusCodes.Status422UnprocessableEntity);

            var publication = new Publication
            {
                Id = Guid.CreateVersion7(now), VideoId = videoId, Platform = request.Platform, Mode = request.Mode,
                Status = PublicationStatus.Queued, AccountId = account.Id, RenderId = render.Id,
                Title = request.Title.Trim(), Description = request.Description, Tags = request.Tags,
                PublishAt = request.PublishAt, MadeForKids = request.MadeForKids, SyntheticMedia = request.SyntheticMedia,
                PaidPromotion = request.PaidPromotion, ConfirmedBy = CurrentUserId(http), ConfirmedAt = now,
                CreatedAt = now, UpdatedAt = now,
            };
            db.Publications.Add(publication);
            AuditLogger.Record(db, clock, CurrentUserId(http), "publication_confirmed", $"{request.Platform}:{videoId}");

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return TypedResults.Conflict("Video này đã có lịch đăng YouTube");
            }

            var jobType = request.Platform == Platform.YouTube ? "PublishYouTube" : "PublishTikTok";
            await queue.EnqueueAsync(jobType, new PublishYouTubePayload(publication.Id), videoId: videoId,
                dedupeKey: $"{jobType}:{publication.Id}", maxAttempts: 5, ct: ct);

            return TypedResults.Accepted((string?)null, (await ToDtosAsync(db, [publication], ct))[0]);
        }).RequireAuthorization("Owner");

        api.MapPost("/publications/{id:guid}/cancel", async Task<Results<Ok<PublicationDto>, NotFound, Conflict<string>, ProblemHttpResult>> (
            Guid id, AppDbContext db, JobQueue queue, PlatformTokenService tokens, IEnumerable<IVideoPublisher> publishers,
            TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            var pub = await db.Publications.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (pub is null) return TypedResults.NotFound();

            if (pub.Status == PublicationStatus.Published)
                return TypedResults.Problem("Video đã công khai, sửa ở YouTube Studio nhé", statusCode: StatusCodes.Status422UnprocessableEntity);
            if (pub.Status is PublicationStatus.Failed or PublicationStatus.Canceled)
                return TypedResults.Conflict("Lần đăng này đã dừng từ trước");

            var job = await db.Jobs.FirstOrDefaultAsync(x => x.VideoId == pub.VideoId
                && (x.Type == "PublishYouTube" || x.Type == "CheckPublication") && (x.Status == JobStatus.Queued || x.Status == JobStatus.Running), ct);
            if (job is not null) await queue.RequestCancelAsync(job.Id, ct);

            var now = clock.GetUtcNow();
            if (pub.Status is PublicationStatus.Processing or PublicationStatus.Scheduled && pub.ExternalId is { } externalId)
            {
                var account = await db.ConnectedAccounts.FirstOrDefaultAsync(x => x.Id == pub.AccountId, ct);
                if (account is null)
                    return TypedResults.Problem("Không còn thấy tài khoản đã nối", statusCode: StatusCodes.Status422UnprocessableEntity);
                var publisher = publishers.First(x => x.Platform == pub.Platform);
                try
                {
                    var accessToken = await tokens.GetAccessTokenAsync(account, ct);
                    await publisher.SetPrivateNoScheduleAsync(accessToken, externalId, ct);
                }
                catch (Exception)
                {
                    return TypedResults.Problem("Chưa hủy được bên YouTube, bạn thử lại nhé", statusCode: StatusCodes.Status502BadGateway);
                }
            }

            pub.Status = PublicationStatus.Canceled;
            pub.UpdatedAt = now;
            AuditLogger.Record(db, clock, CurrentUserId(http), "publication_canceled", $"{pub.Platform}:{pub.VideoId}");
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok((await ToDtosAsync(db, [pub], ct))[0]);
        }).RequireAuthorization("Owner");

        api.MapPost("/publications/{id:guid}/retry", async Task<Results<Ok<PublicationDto>, NotFound, Conflict<string>>> (
            Guid id, AppDbContext db, JobQueue queue, TimeProvider clock, CancellationToken ct) =>
        {
            var pub = await db.Publications.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (pub is null) return TypedResults.NotFound();
            if (pub.Status != PublicationStatus.Failed) return TypedResults.Conflict("Chỉ đăng lại được lần đăng đã lỗi");

            var now = clock.GetUtcNow();
            pub.Status = PublicationStatus.Queued;
            pub.Error = "";
            pub.UpdatedAt = now;
            await db.SaveChangesAsync(ct);

            var jobType = pub.Platform == Platform.YouTube ? "PublishYouTube" : "PublishTikTok";
            await queue.EnqueueAsync(jobType, new PublishYouTubePayload(pub.Id), videoId: pub.VideoId,
                dedupeKey: $"{jobType}:{pub.Id}:retry-{now.ToUnixTimeMilliseconds()}", maxAttempts: 5, ct: ct);

            return TypedResults.Ok((await ToDtosAsync(db, [pub], ct))[0]);
        }).RequireAuthorization("Owner");
    }

    private static async Task<List<PublicationDto>> ToDtosAsync(AppDbContext db, List<Publication> publications, CancellationToken ct)
    {
        if (publications.Count == 0) return [];
        var videoIds = publications.Select(x => x.VideoId).Distinct().ToList();
        var jobs = await db.Jobs.AsNoTracking()
            .Where(x => videoIds.Contains(x.VideoId!.Value) && PublicationJobTypes.Contains(x.Type)
                && (x.Status == JobStatus.Queued || x.Status == JobStatus.Running))
            .ToListAsync(ct);

        return [.. publications.Select(p =>
        {
            var jobId = jobs.FirstOrDefault(j => j.VideoId == p.VideoId)?.Id;
            var url = p.ExternalId is null ? "" : p.Platform switch
            {
                Platform.YouTube => $"https://www.youtube.com/shorts/{p.ExternalId}",
                _ => "",
            };
            return new PublicationDto(p.Id, p.Platform, p.Mode, p.Status, p.Title, p.PublishAt, url, p.Error, jobId, p.UpdatedAt);
        })];
    }

    private static Guid CurrentUserId(HttpContext http) => Guid.Parse(http.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
