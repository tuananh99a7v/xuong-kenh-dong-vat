using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services.Ai;
using XuongKenh.Api.Services.Media;
using XuongKenh.Api.Services.Reports;

namespace XuongKenh.Api.Endpoints;

/// <param name="Answer">Câu trả lời bạn tự chép từ ứng dụng Claude. Có thì không gọi API nữa.</param>
/// <param name="ReportId">Báo cáo tuần đang xin nhận xét (prompt 20 mục 6), chỉ dùng khi Task là Report.</param>
public record AiRequest(AiTask Task, Guid ChannelId, Guid? VideoId, [StringLength(200)] string? Topic, [StringLength(60000)] string? Answer,
    Guid? ReportId = null);

public record AiStatus(bool Enabled, string Model);

public record AiResult(VideoDto? Video = null, List<string>? Hooks = null, List<IdeaDto>? Ideas = null, List<NameSuggestion>? Names = null,
    List<ClaimDto>? Claims = null, List<string>? Report = null);

public record AiRunDto(Guid Id, AiTask Task, string Model, AiRunStatus Status, long InputTokens, long CacheWriteTokens,
    long CacheReadTokens, long OutputTokens, int WebSearches, decimal CostUsd, bool PriceKnown, string Error, DateTimeOffset CreatedAt);

public record AiTaskUsage(AiTask Task, int Count, decimal CostUsd);

public record AiUsageDto(decimal MonthCostUsd, int MonthCount, decimal MonthlyBudgetUsd, List<AiTaskUsage> ByTask, List<AiRunDto> Recent);

public record SetBudgetRequest([Range(0, 100000)] decimal MonthlyUsd);

public static class AiEndpoints
{
    public static void MapAi(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/ai");

        group.MapGet("/status", (IClaudeClient claude, IOptions<ClaudeOptions> options) => new AiStatus(claude.IsEnabled, options.Value.Model));

        group.MapPost("/prompt", async (AiRequest request, AppDbContext db, SourceReader sourceReader, CancellationToken ct) =>
        {
            var video = await LoadVideoAsync(request, db, ct);
            return await BuildAsync(request, video, db, sourceReader, ct);
        });

        group.MapPost("/run", async (AiRequest request, AppDbContext db, IClaudeClient claude, AiBudgetService budget,
            SourceReader sourceReader, IOptions<ClaudeOptions> claudeOptions, TimeProvider clock, CancellationToken ct) =>
        {
            var video = await LoadVideoAsync(request, db, ct);
            var version = video?.Version;

            string answer;
            if (!string.IsNullOrWhiteSpace(request.Answer))
            {
                answer = request.Answer;
                await budget.RecordManualAsync(request.Task, video?.Id, ct);
            }
            else
            {
                var prompt = await BuildAsync(request, video, db, sourceReader, ct);
                var model = claudeOptions.Value.Model;
                var run = await budget.ReserveAsync(request.Task, video?.Id, model, prompt.Prompt, prompt.NeedsWeb, ct)
                    ?? throw new ClaudeException(StatusCodes.Status402PaymentRequired, "Đã gần hết hạn mức tháng này, bạn dán giúp nhé");
                try
                {
                    var reply = await claude.AskAsync(prompt, ct);
                    await budget.FinishAsync(run.Id, AiRunStatus.Done, reply.Usage, "", ct);
                    answer = reply.Text;
                }
                catch (ClaudeException e)
                {
                    await budget.FinishAsync(run.Id, AiRunStatus.Failed, e.Usage, e.Message, ct);
                    throw;
                }
            }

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

                case AiTask.Verify:
                    var claimAnswers = AiAnswers.Claims(answer) ?? throw Unreadable();
                    var pages = await sourceReader.ReadAsync([.. video!.Sources.Select(x => x.Url)], ct);
                    var verified = ClaimVerification.Verify(video, claimAnswers, pages, clock.GetUtcNow());
                    await db.Claims.Where(x => x.VideoId == video.Id).ExecuteDeleteAsync(ct);
                    db.Claims.AddRange(verified);
                    await db.SaveChangesAsync(ct);
                    return new AiResult(Claims: [.. verified.Select(x => ClaimDto.From(x, isStale: false))]);

                case AiTask.Report:
                    var lessons = AiAnswers.Report(answer);
                    return lessons.Count > 0 ? new AiResult(Report: lessons) : throw Unreadable();

                default:
                    var ideas = AiAnswers.Ideas(answer, clock.GetUtcNow()) ?? throw Unreadable();
                    db.Ideas.AddRange(ideas);
                    await db.SaveChangesAsync(ct);
                    return new AiResult(Ideas: [.. ideas.Select(IdeaDto.From)]);
            }
        });

        group.MapGet("/usage", async (AppDbContext db, IOptions<ClaudeOptions> claudeOptions, AiBudgetService budget, TimeProvider clock, CancellationToken ct) =>
        {
            var monthStart = AiBudgetService.StartOfVnMonth(clock.GetUtcNow());
            var thisMonth = await db.AiRuns.AsNoTracking().Where(x => x.CreatedAt >= monthStart).ToListAsync(ct);
            var byTask = thisMonth.GroupBy(x => x.Task)
                .Select(g => new AiTaskUsage(g.Key, g.Count(), g.Sum(x => x.CostUsd)))
                .OrderByDescending(x => x.CostUsd).ToList();
            var recent = await db.AiRuns.AsNoTracking().OrderByDescending(x => x.CreatedAt).Take(20).ToListAsync(ct);

            return new AiUsageDto(
                thisMonth.Sum(x => x.CostUsd), thisMonth.Count, await budget.GetMonthlyBudgetAsync(ct), byTask,
                [.. recent.Select(x => ToDto(x, claudeOptions.Value))]);
        });

        group.MapPut("/budget", async (SetBudgetRequest request, AiBudgetService budget, CancellationToken ct) =>
        {
            await budget.SetMonthlyBudgetAsync(request.MonthlyUsd, ct);
            return TypedResults.NoContent();
        }).RequireAuthorization("Owner");
    }

    private static AiRunDto ToDto(AiRun x, ClaudeOptions options) => new(x.Id, x.Task, x.Model, x.Status, x.InputTokens,
        x.CacheWriteTokens, x.CacheReadTokens, x.OutputTokens, x.WebSearches, x.CostUsd,
        PriceKnown: x.Model == "thu-cong" || options.PricingFor(x.Model) is not null, x.Error, x.CreatedAt);

    private static ClaudeException Unreadable() =>
        new(StatusCodes.Status422UnprocessableEntity, "Câu trả lời chưa đúng mẫu, bạn thử lại nhé");

    private static async Task<Video?> LoadVideoAsync(AiRequest request, AppDbContext db, CancellationToken ct)
    {
        if (request.Task is not (AiTask.Script or AiTask.Hooks or AiTask.Verify)) return null;
        return await db.Videos.Include(x => x.Posts).FirstOrDefaultAsync(x => x.Id == request.VideoId, ct)
            ?? throw new ClaudeException(StatusCodes.Status404NotFound, "Không thấy video này");
    }

    private static async Task<AiPrompt> BuildAsync(AiRequest request, Video? video, AppDbContext db, SourceReader sourceReader, CancellationToken ct)
    {
        if (request.Task == AiTask.Verify)
            return AiPrompts.Verify(video!, await sourceReader.ReadAsync([.. video!.Sources.Select(x => x.Url)], ct));

        var channel = await db.Channels.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.ChannelId, ct)
            ?? throw new ClaudeException(StatusCodes.Status404NotFound, "Không thấy kênh này");

        if (request.Task == AiTask.Report)
            return await BuildReportAsync(request, channel, db, ct);

        return request.Task switch
        {
            AiTask.Script => AiPrompts.Script(channel, video!, video!.SeriesId is { } seriesId
                ? await db.Series.AsNoTracking().FirstOrDefaultAsync(x => x.Id == seriesId, ct) : null),
            AiTask.Hooks => AiPrompts.Hooks(channel, video!),
            AiTask.Names => AiPrompts.Names(channel),
            _ => AiPrompts.Ideas(channel, request.Topic, await db.Ideas.Select(x => x.Animal).Distinct().OrderBy(x => x).ToListAsync(ct)),
        };
    }

    private static async Task<AiPrompt> BuildReportAsync(AiRequest request, Channel channel, AppDbContext db, CancellationToken ct)
    {
        var report = await db.WeeklyReports.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.ReportId && x.ChannelId == request.ChannelId, ct)
            ?? throw new ClaudeException(StatusCodes.Status404NotFound, "Không thấy báo cáo này");
        var numbers = WeeklyNumbers.Parse(report.Numbers);

        var zone = RecurringScheduler.Zone;
        var weekStartMidnight = report.WeekStart.ToDateTime(TimeOnly.MinValue);
        var weekStartTs = new DateTimeOffset(weekStartMidnight, zone.GetUtcOffset(weekStartMidnight));
        var weekEndTs = weekStartTs.AddDays(7);

        var titles = await db.Videos.AsNoTracking()
            .Where(x => x.ChannelId == request.ChannelId && x.Posts.Any(p => p.PublishedAt >= weekStartTs && p.PublishedAt < weekEndTs))
            .Select(x => x.Title).Distinct().Take(20).ToListAsync(ct);

        return AiPrompts.Report(channel, numbers, titles);
    }
}
