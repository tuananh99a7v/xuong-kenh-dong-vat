using System.IO.Compression;
using System.Text;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services.Media;
using XuongKenh.Api.Services.Render;

namespace XuongKenh.Api.Endpoints;

public static class RenderEndpoints
{
    private const long MinFreeBytes = 1_000_000_000L;

    public static void MapRenders(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/videos/{id:guid}");
        group.MapPost("/renders", PostAsync);
        group.MapGet("/renders", GetListAsync);
        // ZipArchiveEntry vẫn ghi local file header đồng bộ ngay trong DisposeAsync khi ghi "thẳng ra kho lưu trữ"
        // (không nén, không seek được) — lỗi đã biết của System.IO.Compression. Chỉ bật IO đồng bộ cho riêng
        // đường dẫn này, không đổi mặc định của cả app.
        group.MapGet("/package.zip", PackageAsync).AddEndpointFilter(async (context, next) =>
        {
            var feature = context.HttpContext.Features.Get<IHttpBodyControlFeature>();
            if (feature is not null) feature.AllowSynchronousIO = true;
            return await next(context);
        });
    }

    private static async Task<Results<Ok<RenderDto>, Accepted<RenderDto>, NotFound, ProblemHttpResult>> PostAsync(
        Guid id, CreateRenderRequest request, AppDbContext db, IMediaStore store, JobQueue queue, TimeProvider clock, CancellationToken ct)
    {
        var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (video is null) return TypedResults.NotFound();

        var settings = await EditState.EnsureSettingsAsync(db, id, ct);
        var plan = await RenderInputBuilder.BuildAsync(db, video, settings, request.Profile, ct);

        if (!plan.CanRender)
        {
            var issues = plan.Results.Where(x => x.Blocking).Select(x => new RenderIssue(x.SceneId, x.Problems)).ToList();
            return TypedResults.Problem(detail: "Video chưa đủ để xuất, bạn xem lại màn Dựng",
                statusCode: StatusCodes.Status422UnprocessableEntity, extensions: new Dictionary<string, object?> { ["issues"] = issues });
        }

        // Ổ còn dưới 1 GB thì không nhận dựng nữa, để không dựng dở rồi hết chỗ giữa chừng.
        if (new DriveInfo(store.Root).AvailableFreeSpace < MinFreeBytes)
            return TypedResults.Problem(detail: "Ổ đĩa gần đầy, bạn dọn bớt rồi thử lại nhé", statusCode: StatusCodes.Status507InsufficientStorage);

        var hash = RenderInputBuilder.Hash(plan.Inputs);

        // Cùng băm, cùng loại, tệp còn thì trả bản cũ luôn, không dựng lại.
        var reusable = await db.Renders.Include(r => r.Asset)
            .Where(r => r.VideoId == id && r.Profile == request.Profile && r.InputHash == hash && r.AssetId != null)
            .OrderByDescending(r => r.CreatedAt).FirstOrDefaultAsync(ct);
        if (reusable?.Asset is { DeletedAt: null })
            return TypedResults.Ok(RenderDto.From(reusable, isOutdated: false));

        var now = clock.GetUtcNow();
        var render = new Render
        {
            Id = Guid.CreateVersion7(now),
            VideoId = id,
            Profile = request.Profile,
            InputHash = hash,
            Scenes = [.. plan.Results.Select(x => new RenderScene(x.SceneId, x.Frames))],
            CreatedAt = now,
        };
        db.Renders.Add(render);
        await db.SaveChangesAsync(ct);

        // dedupeKey theo mã video, loại và băm: bấm hai lần không tạo hai việc, nhưng sửa xong (băm đổi) xuất
        // lại là một việc mới, không bao giờ bị trả về việc cũ.
        var job = await queue.EnqueueAsync(RenderVideoHandler.Type, new RenderVideoPayload(render.Id, plan.Inputs),
            videoId: id, dedupeKey: $"render:{id}:{request.Profile}:{hash}", maxAttempts: RenderVideoHandler.MaxAttempts, ct: ct);
        render.JobId = job.Id;
        await db.SaveChangesAsync(ct);

        return TypedResults.Accepted((string?)null, RenderDto.From(render, isOutdated: false));
    }

    private static async Task<Results<Ok<List<RenderDto>>, NotFound>> GetListAsync(Guid id, AppDbContext db, CancellationToken ct)
    {
        var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (video is null) return TypedResults.NotFound();

        var renders = await db.Renders.AsNoTracking().Where(x => x.VideoId == id).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        if (renders.Count == 0) return TypedResults.Ok(new List<RenderDto>());

        // isOutdated: so băm hiện tại (tính lại từ trạng thái bây giờ) với băm lúc dựng, cho mỗi loại có mặt.
        var settings = await EditState.EnsureSettingsAsync(db, id, ct);
        Dictionary<RenderProfile, string> currentHashes = [];
        foreach (var profile in renders.Select(x => x.Profile).Distinct())
        {
            var plan = await RenderInputBuilder.BuildAsync(db, video, settings, profile, ct);
            currentHashes[profile] = RenderInputBuilder.Hash(plan.Inputs);
        }

        return TypedResults.Ok(renders.Select(r => RenderDto.From(r, isOutdated: r.InputHash != currentHashes[r.Profile])).ToList());
    }

    /// <summary>Gói vật liệu gốc để dựng tay ở chỗ khác: clip gốc, giọng gốc, phụ đề, kịch bản, nguồn cảnh.
    /// Ghi thẳng ra luồng phản hồi, không dựng cả tệp zip trong bộ nhớ trước.</summary>
    private static async Task<IResult> PackageAsync(Guid id, AppDbContext db, IMediaStore store, CancellationToken ct)
    {
        var video = await db.Videos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (video is null) return Results.NotFound();

        var settings = await EditState.EnsureSettingsAsync(db, id, ct);
        var planned = await EditState.PlanScenesAsync(db, video, ct);
        var (results, _, _) = EditPlanner.Build(planned, settings.PauseMs);
        var timed = video.Scenes.Zip(results, (s, r) => new TimedScene(s.Narration, s.OnScreenText, r.VoiceMs, r.Frames)).ToList();
        var srt = Subtitles.ToSrt(Subtitles.Build(timed));

        var clipsBySceneRaw = await db.SceneClips.AsNoTracking().Include(x => x.Asset)
            .Where(x => x.VideoId == id).OrderBy(x => x.SortOrder).ToListAsync(ct);
        var clipsByScene = clipsBySceneRaw.GroupBy(x => x.SceneId).ToDictionary(g => g.Key, g => g.ToList());

        var voicesBySceneRaw = await db.VoiceTakes.AsNoTracking().Include(x => x.Asset)
            .Where(x => x.VideoId == id && x.IsSelected).ToListAsync(ct);
        var voiceByScene = voicesBySceneRaw.ToDictionary(x => x.SceneId);

        var clipCredits = await ClipCredits.LoadOneAsync(db, id, ct);
        var creditLines = AllCredits(video, clipCredits).Select(CreditLine).Where(x => x.Length > 0).ToList();

        var scriptText = BuildScriptText(video);
        var fileName = $"{Slug(video.Title)}.zip";

        return Results.Stream(async stream =>
        {
            // Dispose đồng bộ của ZipArchive ghi mục lục cuối tệp bằng Stream.Write đồng bộ, mà luồng phản hồi
            // HTTP không cho ghi đồng bộ: phải dùng await using để gọi DisposeAsync.
            await using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);

            for (var i = 0; i < video.Scenes.Count; i++)
            {
                var scene = video.Scenes[i];
                var clips = clipsByScene.GetValueOrDefault(scene.Id, []);
                for (var c = 0; c < clips.Count; c++)
                {
                    var asset = clips[c].Asset!;
                    await WriteFileEntryAsync(zip, $"01-canh/canh-{i + 1:00}-clip-{c + 1:00}{Path.GetExtension(asset.FilePath)}",
                        store.Resolve(asset.FilePath), ct);
                }
                if (voiceByScene.TryGetValue(scene.Id, out var take) && take.Asset is { } voiceAsset)
                    await WriteFileEntryAsync(zip, $"02-giong/canh-{i + 1:00}{Path.GetExtension(voiceAsset.FilePath)}",
                        store.Resolve(voiceAsset.FilePath), ct);
            }

            await WriteTextEntryAsync(zip, "phu-de.srt", srt, ct);
            await WriteTextEntryAsync(zip, "kich-ban.txt", scriptText, ct);
            await WriteTextEntryAsync(zip, "nguon-canh.txt", string.Join('\n', creditLines), ct);
        }, "application/zip", fileName);
    }

    private static async Task WriteFileEntryAsync(ZipArchive zip, string entryName, string sourcePath, CancellationToken ct)
    {
        if (!File.Exists(sourcePath)) return;
        var entry = zip.CreateEntry(entryName, CompressionLevel.NoCompression);
        await using var entryStream = entry.Open();
        await using var source = File.OpenRead(sourcePath);
        await source.CopyToAsync(entryStream, ct);
    }

    private static async Task WriteTextEntryAsync(ZipArchive zip, string entryName, string content, CancellationToken ct)
    {
        var entry = zip.CreateEntry(entryName);
        await using var entryStream = entry.Open();
        var bytes = new UTF8Encoding(false).GetBytes(content);
        await entryStream.WriteAsync(bytes, ct);
    }

    private static string BuildScriptText(Video video)
    {
        var sb = new StringBuilder(video.Title);
        for (var i = 0; i < video.Scenes.Count; i++)
        {
            var scene = video.Scenes[i];
            sb.Append($"\n\nCảnh {i + 1}");
            if (scene.Narration.Length > 0) sb.Append($"\nLời đọc: {scene.Narration}");
            if (scene.OnScreenText.Length > 0) sb.Append($"\nChữ trên màn hình: {scene.OnScreenText}");
        }
        return sb.ToString();
    }

    // Cùng cách với allCredits/creditLine ở frontend/src/app/core/script-text.ts, để nguồn-canh.txt khớp
    // với phần ghi công đã chép vào mô tả khi đăng.
    private static List<FootageCredit> AllCredits(Video video, List<FootageCredit> clipCredits)
    {
        HashSet<string> seen = [];
        List<FootageCredit> merged = [];
        foreach (var c in video.Credits.Concat(clipCredits))
        {
            if (string.IsNullOrEmpty(c.Link) || !seen.Add(c.Link)) continue;
            merged.Add(c);
        }
        return merged;
    }

    private static string CreditLine(FootageCredit c) => c.License == "Tự quay, tự vẽ" ? "" : string.Join(", ",
        new[] { c.Author, c.License, c.License.StartsWith("CC", StringComparison.Ordinal) ? "đã cắt và chỉnh" : "", c.Link }.Where(x => x.Length > 0));

    private static string Slug(string title)
    {
        var slug = new string([.. title.Select(ch => char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : '-')]).Trim('-');
        return slug.Length > 0 ? slug : "video";
    }
}
