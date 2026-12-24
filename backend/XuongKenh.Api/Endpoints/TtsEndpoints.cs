using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services;
using XuongKenh.Api.Services.Voice;

namespace XuongKenh.Api.Endpoints;

public static class TtsEndpoints
{
    private const string VoicesCacheKey = "tts-voices-vi-VN";
    private const string Provider = "Azure";

    public static void MapTts(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/tts");
        group.MapGet("/voices", GetVoicesAsync);
        group.MapGet("/usage", GetUsageAsync);
        group.MapPost("/preview", PreviewAsync);

        api.MapPost("/videos/{id:guid}/voice/tts", EnqueueAsync);
    }

    private static async Task<IResult> GetVoicesAsync(ITtsProvider tts, IMemoryCache cache, CancellationToken ct)
    {
        if (!tts.IsEnabled) return Results.Ok(new List<TtsVoiceInfo>());
        try
        {
            // Nhớ 24 giờ: danh sách giọng của Azure gần như không đổi, đỡ gọi lại mỗi lần mở Thiết lập.
            var voices = await cache.GetOrCreateAsync(VoicesCacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24);
                return await tts.ListVoicesAsync(ct);
            });
            return Results.Ok(voices);
        }
        catch (TtsUnauthorizedException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status502BadGateway);
        }
        catch (TtsRateLimitException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status429TooManyRequests);
        }
    }

    private static async Task<TtsUsageDto> GetUsageAsync(AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var month = new DateOnly(now.Year, now.Month, 1);
        var characters = await db.TtsUsages.AsNoTracking().Where(x => x.Provider == Provider && x.Month == month)
            .Select(x => (long?)x.Characters).FirstOrDefaultAsync(ct) ?? 0;
        return new TtsUsageDto(characters, TtsUsageTracker.AzureFreeTierLimit);
    }

    private static async Task<IResult> PreviewAsync(TtsPreviewRequest request, ITtsProvider tts, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        if (!tts.IsEnabled) return Results.Problem("Chưa có khóa Azure Speech", statusCode: StatusCodes.Status503ServiceUnavailable);
        var text = Text.Clip(request.Text, 200);
        if (text.Length == 0) return Results.BadRequest();

        try
        {
            var audio = await tts.SynthesizeAsync(Text.StripThousandsSeparators(text), request.Voice, request.Rate, ct);
            await TtsUsageTracker.AddAsync(db, Provider, audio.Characters, clock, ct);
            return Results.File(audio.Bytes, "audio/wav");
        }
        catch (TtsUnauthorizedException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status502BadGateway);
        }
        catch (TtsRateLimitException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status429TooManyRequests);
        }
    }

    private static async Task<Results<Accepted<object>, NotFound, BadRequest<string>>> EnqueueAsync(
        Guid id, TtsEnqueueRequest request, AppDbContext db, JobQueue queue, CancellationToken ct)
    {
        var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (video is null) return TypedResults.NotFound();

        var channel = await db.Channels.AsNoTracking().FirstOrDefaultAsync(x => x.Id == video.ChannelId, ct);
        var voice = request.Voice ?? channel?.TtsVoice ?? "";
        var rate = request.Rate ?? channel?.TtsRate ?? 1;
        if (voice.Length == 0) return TypedResults.BadRequest("Chưa chọn giọng máy, bạn vào Thiết lập chọn giọng trước nhé");

        var selectedByScene = await db.VoiceTakes.AsNoTracking().Include(x => x.Asset)
            .Where(x => x.VideoId == id && x.IsSelected).ToDictionaryAsync(x => x.SceneId, ct);

        var targets = video.Scenes.Where(s => s.Narration.Trim().Length > 0).Where(scene =>
        {
            var current = selectedByScene.GetValueOrDefault(scene.Id);
            if (request.SceneIds is null) return current is null; // tự động: chỉ đọc cảnh chưa có giọng
            if (!request.SceneIds.Contains(scene.Id)) return false;
            // Không thay giọng người thật, kể cả khi người dùng chỉ rõ cảnh.
            return current is null || current.Asset!.Origin == MediaOrigin.Tts;
        }).ToList();

        foreach (var scene in targets)
            await queue.EnqueueAsync(SynthesizeVoiceHandler.Type, new SynthesizeVoicePayload(id, scene.Id, voice, rate), videoId: id, ct: ct);

        return TypedResults.Accepted((string?)null, (object)new { count = targets.Count });
    }
}
