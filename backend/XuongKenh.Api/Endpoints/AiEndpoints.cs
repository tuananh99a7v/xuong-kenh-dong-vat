using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Ai;
using XuongKenh.Api.Services.Media;

namespace XuongKenh.Api.Endpoints;

public enum AiTask { Script, Hooks, Ideas, Names }

/// <param name="Answer">Câu trả lời bạn tự chép từ ứng dụng Claude. Có thì không gọi API nữa.</param>
public record AiRequest(AiTask Task, Guid ChannelId, Guid? VideoId, [StringLength(200)] string? Topic, [StringLength(60000)] string? Answer);

public record AiStatus(bool Enabled, string Model);

public record AiResult(VideoDto? Video = null, List<string>? Hooks = null, List<IdeaDto>? Ideas = null, List<NameSuggestion>? Names = null);

public static class AiEndpoints
{
    public static void MapAi(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/ai");

        group.MapGet("/status", (IClaudeClient claude, IOptions<ClaudeOptions> options) => new AiStatus(claude.IsEnabled, options.Value.Model));

        group.MapPost("/prompt", async (AiRequest request, AppDbContext db, CancellationToken ct) =>
        {
            var video = await LoadVideoAsync(request, db, ct);
            return await BuildAsync(request, video, db, ct);
        });

        group.MapPost("/run", async (AiRequest request, AppDbContext db, IClaudeClient claude, TimeProvider clock, CancellationToken ct) =>
        {
            var video = await LoadVideoAsync(request, db, ct);
            var version = video?.Version;
            var answer = !string.IsNullOrWhiteSpace(request.Answer)
                ? request.Answer
                : await claude.AskAsync(await BuildAsync(request, video, db, ct), ct);

            switch (request.Task)
            {
                case AiTask.Script:
                    var script = AiAnswers.Script(answer) ?? throw Unreadable();
                    // Claude có thể viết mất một lúc, nên đọc lại video trước khi ghi.
                    db.ChangeTracker.Clear();
                    video = (await LoadVideoAsync(request, db, ct))!;
                    if (video.Version != version)
                        throw new ClaudeException(StatusCodes.Status409Conflict, "Video vừa được sửa trong lúc Claude viết, bạn bấm lại nhé");
                    video.Scenes = script.Scenes;
                    if (script.Caption.Length > 0) video.Caption = script.Caption;
                    if (script.Tags.Length > 0) video.Tags = script.Tags;
                    if (AiPrompts.NeedsWeb(video))
                    {
                        if (script.Facts.Length > 0) video.Facts = script.Facts;
                        if (script.Sources.Count > 0) video.Sources = script.Sources;
                    }
                    video.AiDraft = true;
                    video.UpdatedAt = clock.GetUtcNow();
                    await db.SaveChangesAsync(ct);
                    return new AiResult(Video: VideoDto.From(video, await ClipCredits.LoadOneAsync(db, video.Id, ct)));

                case AiTask.Hooks:
                    var hooks = AiAnswers.Hooks(answer);
                    return hooks.Count > 0 ? new AiResult(Hooks: hooks) : throw Unreadable();

                case AiTask.Names:
                    var names = AiAnswers.Names(answer);
                    return names.Count > 0 ? new AiResult(Names: names) : throw Unreadable();

                default:
                    var ideas = AiAnswers.Ideas(answer, clock.GetUtcNow()) ?? throw Unreadable();
                    db.Ideas.AddRange(ideas);
                    await db.SaveChangesAsync(ct);
                    return new AiResult(Ideas: [.. ideas.Select(IdeaDto.From)]);
            }
        });
    }

    private static ClaudeException Unreadable() =>
        new(StatusCodes.Status422UnprocessableEntity, "Câu trả lời chưa đúng mẫu, bạn thử lại nhé");

    private static async Task<Video?> LoadVideoAsync(AiRequest request, AppDbContext db, CancellationToken ct)
    {
        if (request.Task is not (AiTask.Script or AiTask.Hooks)) return null;
        return await db.Videos.Include(x => x.Posts).FirstOrDefaultAsync(x => x.Id == request.VideoId, ct)
            ?? throw new ClaudeException(StatusCodes.Status404NotFound, "Không thấy video này");
    }

    private static async Task<AiPrompt> BuildAsync(AiRequest request, Video? video, AppDbContext db, CancellationToken ct)
    {
        var channel = await db.Channels.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.ChannelId, ct)
            ?? throw new ClaudeException(StatusCodes.Status404NotFound, "Không thấy kênh này");
        return request.Task switch
        {
            AiTask.Script => AiPrompts.Script(channel, video!),
            AiTask.Hooks => AiPrompts.Hooks(channel, video!),
            AiTask.Names => AiPrompts.Names(channel),
            _ => AiPrompts.Ideas(channel, request.Topic, await db.Ideas.Select(x => x.Animal).Distinct().OrderBy(x => x).ToListAsync(ct)),
        };
    }
}
