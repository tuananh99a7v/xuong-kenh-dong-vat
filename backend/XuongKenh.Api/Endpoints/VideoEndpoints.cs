using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services;
using XuongKenh.Api.Services.Media;
using XuongKenh.Api.Services.Metrics;

namespace XuongKenh.Api.Endpoints;

public static class VideoEndpoints
{
    public static void MapVideos(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/videos");

        group.MapGet("/", async (Guid? channelId, AppDbContext db, CancellationToken ct) =>
        {
            var videos = await db.Videos.AsNoTracking().Include(x => x.Posts)
                .Where(x => channelId == null || x.ChannelId == channelId).ToListAsync(ct);
            var credits = await ClipCredits.LoadAsync(db, [.. videos.Select(x => x.Id)], ct);
            return videos.OrderBy(x => x.PublishDate ?? DateOnly.MaxValue).ThenBy(x => x.CreatedAt).ThenBy(x => x.Id)
                .Select(x => VideoDto.From(x, credits.GetValueOrDefault(x.Id, [])));
        });

        group.MapGet("/{id:guid}", async Task<Results<Ok<VideoDto>, NotFound>> (Guid id, AppDbContext db, CancellationToken ct) =>
            await db.Videos.AsNoTracking().Include(x => x.Posts).FirstOrDefaultAsync(x => x.Id == id, ct) is { } video
                ? TypedResults.Ok(VideoDto.From(video, await ClipCredits.LoadOneAsync(db, id, ct)))
                : TypedResults.NotFound());

        group.MapPost("/", async Task<Results<Created<VideoDto>, NotFound>> (CreateVideoRequest request, AppDbContext db, VideoFactory factory, CancellationToken ct) =>
        {
            Video video;
            if (string.IsNullOrEmpty(request.IdeaId))
            {
                video = factory.Blank(request.ChannelId);
            }
            else if (await db.Scripts.AsNoTracking().Include(x => x.Idea).FirstOrDefaultAsync(x => x.IdeaId == request.IdeaId, ct) is { } script)
            {
                video = factory.FromScript(script, request.ChannelId);
            }
            else if (await db.Ideas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.IdeaId, ct) is { } idea)
            {
                video = factory.FromIdea(idea, request.ChannelId);
            }
            else
            {
                return TypedResults.NotFound();
            }

            if (request.SeriesId is { } seriesId)
            {
                var series = await db.Series.AsNoTracking().FirstOrDefaultAsync(x => x.Id == seriesId, ct);
                if (series is null) return TypedResults.NotFound();
                if (await SeriesEndpoints.NextEpisodeAsync(db, seriesId, ct) is not { } episodeNo) return TypedResults.NotFound();
                VideoFactory.ApplySeries(video, series, episodeNo);
            }

            db.Videos.Add(video);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"/api/videos/{video.Id}", VideoDto.From(video, []));
        });

        // Trả về 409 kèm bản mới nhất khi video đã được sửa ở máy khác.
        group.MapPut("/{id:guid}", async Task<Results<Ok<VideoDto>, NotFound, Conflict<VideoDto>, ValidationProblem>> (
            Guid id, UpdateVideoRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var video = await db.Videos.Include(x => x.Posts).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (video is null) return TypedResults.NotFound();
            var clipCredits = await ClipCredits.LoadOneAsync(db, id, ct);
            if (video.Version != request.Version) return TypedResults.Conflict(VideoDto.From(video, clipCredits));

            if (ResolveSceneIds(request.Scenes) is not { } scenes)
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["scenes"] = ["Hai cảnh trong video đang trùng mã, bạn tải lại trang rồi thử lại nhé"] });

            Apply(video, request, scenes, clock.GetUtcNow());
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
                var current = await db.Videos.AsNoTracking().Include(x => x.Posts).FirstOrDefaultAsync(x => x.Id == id, ct);
                return current is null ? TypedResults.NotFound() : TypedResults.Conflict(VideoDto.From(current, clipCredits));
            }
            return TypedResults.Ok(VideoDto.From(video, clipCredits));
        });

        group.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound, ProblemHttpResult>> (Guid id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var hasActivePublication = await db.Publications.AsNoTracking().AnyAsync(x => x.VideoId == id
                && (x.Status == PublicationStatus.Uploading || x.Status == PublicationStatus.Processing || x.Status == PublicationStatus.Scheduled), ct);
            if (hasActivePublication)
                return TypedResults.Problem("Video này đang có lịch đăng YouTube, hủy lịch trước", statusCode: StatusCodes.Status409Conflict);

            var now = clock.GetUtcNow();
            var count = await db.Videos.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.DeletedAt, now), ct);
            return count == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
        });

        group.MapPost("/{id:guid}/restore", async Task<Results<Ok<VideoDto>, NotFound>> (Guid id, AppDbContext db, CancellationToken ct) =>
        {
            await db.Videos.IgnoreQueryFilters().Where(x => x.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.DeletedAt, (DateTimeOffset?)null), ct);
            var video = await db.Videos.AsNoTracking().Include(x => x.Posts).FirstOrDefaultAsync(x => x.Id == id, ct);
            return video is null ? TypedResults.NotFound() : TypedResults.Ok(VideoDto.From(video, await ClipCredits.LoadOneAsync(db, id, ct)));
        });

        group.MapGet("/{id:guid}/calendar.ics", async Task<Results<ContentHttpResult, NotFound, ProblemHttpResult>> (
            Guid id, AppDbContext db, IConfiguration config, TimeProvider clock, HttpRequest request, CancellationToken ct) =>
        {
            var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (video is null) return TypedResults.NotFound();
            if (video.PublishDate is not { } publishDate)
                return TypedResults.Problem("Video chưa xếp lịch nên chưa có ngày để nhắc", statusCode: StatusCodes.Status422UnprocessableEntity);

            var channel = await db.Channels.AsNoTracking().FirstAsync(x => x.Id == video.ChannelId, ct);
            var baseUrl = config["PUBLIC_URL"] is { Length: > 0 } configured ? configured.TrimEnd('/') : $"{request.Scheme}://{request.Host}";
            var videoUrl = $"{baseUrl}/video/{video.Id}/dang";
            var ics = CalendarIcs.BuildVideoReminder(video.Id, video.Title, publishDate, channel.PostTime, videoUrl, clock.GetUtcNow());
            return TypedResults.Text(ics, "text/calendar; charset=utf-8");
        });

        api.MapPost("/schedule", (ScheduleRequest request, ScheduleService schedule, CancellationToken ct) => schedule.FillAsync(request, ct));

        api.MapPost("/schedule/undo", async (ScheduleResult result, ScheduleService schedule, CancellationToken ct) =>
        {
            await schedule.UndoAsync(result, ct);
            return TypedResults.NoContent();
        });
    }

    /// <summary>Sinh mã cho cảnh chưa có mã. Null nghĩa là trong video có hai cảnh trùng mã.</summary>
    private static List<Scene>? ResolveSceneIds(List<Scene> scenes)
    {
        var resolved = scenes.Select(x => new Scene
        {
            Id = x.Id == Guid.Empty ? Guid.CreateVersion7() : x.Id,
            Narration = x.Narration,
            OnScreenText = x.OnScreenText,
            Footage = x.Footage,
            Keyword = x.Keyword,
        }).ToList();
        return resolved.Select(x => x.Id).Distinct().Count() == resolved.Count ? resolved : null;
    }

    private static void Apply(Video video, UpdateVideoRequest request, List<Scene> scenes, DateTimeOffset now)
    {
        video.Title = request.Title.Trim();
        video.Stage = request.Stage;
        video.PublishDate = request.PublishDate;
        video.Scenes = scenes;
        video.Caption = request.Caption;
        video.Tags = request.Tags;
        video.Facts = request.Facts;
        video.Sources = [.. request.Sources
            .Select(x => new SourceRef { Name = Text.Clip(x.Name, 300), Url = Text.HttpUrl(x.Url) })
            .Where(x => x.Url.Length > 0)];
        video.AiDraft = request.AiDraft;
        video.Credits = request.Credits;
        video.DoneChecks = [.. request.DoneChecks.Distinct()];
        video.SpeciesId = request.SpeciesId;
        video.HookType = request.HookType;
        video.SeriesId = request.SeriesId;
        video.EpisodeNo = request.EpisodeNo;
        video.UpdatedAt = now;

        foreach (var platform in Enum.GetValues<Platform>())
        {
            var input = request.Posts.LastOrDefault(x => x.Platform == platform);
            var post = video.Posts.FirstOrDefault(x => x.Platform == platform);
            if (post is null)
            {
                post = new VideoPost { VideoId = video.Id, Platform = platform };
                Fill(post, input, now);
                if (!post.IsEmpty) video.Posts.Add(post);
            }
            else
            {
                Fill(post, input, now);
                if (post.IsEmpty) video.Posts.Remove(post);
            }
        }
    }

    /// <summary>Từ prompt 19, chỉ ghi Url/PublishedAt — số liệu (Views..NewFollowers) do MetricsWriter ghi
    /// qua POST /api/videos/{id}/metrics, Fill không được đụng tới kẻo tự lưu một trường khác lại xóa trắng
    /// số mới nhất vừa lấy tự động (docs/04 mục 4). Dán link YouTube cũ thì tự đọc mã video từ link để
    /// SyncMetrics theo dõi luôn (mục 4); lần đầu có link mà chưa biết giờ đăng thì coi như đăng ngay lúc này.</summary>
    private static void Fill(VideoPost post, PostDto? input, DateTimeOffset now)
    {
        var url = input?.Url?.Trim() ?? "";
        post.Url = url;
        if (post.Platform == Platform.YouTube && url.Length > 0 && YouTubeLinkParser.ExtractVideoId(url) is { } videoId)
            post.ExternalId = videoId;
        post.PublishedAt = input?.PublishedAt ?? post.PublishedAt ?? (url.Length > 0 ? now : null);
    }
}
