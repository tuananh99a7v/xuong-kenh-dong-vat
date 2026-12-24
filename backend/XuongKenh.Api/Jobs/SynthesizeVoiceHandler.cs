using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services;
using XuongKenh.Api.Services.Media;
using XuongKenh.Api.Services.Voice;

namespace XuongKenh.Api.Jobs;

public record SynthesizeVoicePayload(Guid VideoId, Guid SceneId, string Voice, double Rate);

/// <summary>Đọc một cảnh bằng giọng máy. Cảnh đã có lần thu cùng lời, cùng giọng, cùng tốc độ thì chọn
/// lại lần đó, không gọi lại kho giọng máy.</summary>
public class SynthesizeVoiceHandler(AppDbContext db, IMediaStore store, ITtsProvider tts, TimeProvider clock) : IJobHandler
{
    public static string Type => "SynthesizeVoice";
    public static int MaxAttempts => 3;

    public async Task<object?> RunAsync(JobContext job, CancellationToken ct)
    {
        var payload = job.Payload<SynthesizeVoicePayload>();
        var video = await db.Videos.FirstOrDefaultAsync(x => x.Id == payload.VideoId, ct);
        var scene = video?.Scenes.FirstOrDefault(x => x.Id == payload.SceneId);
        if (video is null || scene is null || scene.Narration.Trim().Length == 0) return null;

        var voiceName = VoiceName(payload.Voice, payload.Rate);
        var narrationHash = Text.NarrationHash(scene.Narration);

        var existing = await db.VoiceTakes.Include(x => x.Asset)
            .Where(x => x.VideoId == payload.VideoId && x.SceneId == payload.SceneId
                && x.NarrationHash == narrationHash && x.VoiceName == voiceName && x.Asset!.Status == MediaStatus.Ready)
            .FirstOrDefaultAsync(ct);
        if (existing is not null)
        {
            if (!existing.IsSelected)
            {
                await db.VoiceTakes.Where(x => x.VideoId == payload.VideoId && x.SceneId == payload.SceneId)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsSelected, false), ct);
                existing.IsSelected = true;
                await db.SaveChangesAsync(ct);
            }
            job.Report(100, "Xong (dùng lại lần đọc trước)");
            return null;
        }

        job.Report(20, "Đang đọc bằng giọng máy");
        var audio = await tts.SynthesizeAsync(Text.StripThousandsSeparators(scene.Narration), payload.Voice, payload.Rate, ct);

        job.Report(70, "Đang lưu tệp");
        var now = clock.GetUtcNow();
        var assetId = Guid.CreateVersion7(now);
        var relative = store.RelativePath(assetId, "", "wav");
        var finalPath = store.Resolve(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);
        await File.WriteAllBytesAsync(finalPath, audio.Bytes, ct);
        var probe = await Ffmpeg.ProbeAsync(finalPath, ct);

        db.MediaAssets.Add(new MediaAsset
        {
            Id = assetId, Kind = MediaKind.Audio, Origin = MediaOrigin.Tts, Status = MediaStatus.Ready,
            Title = $"Giọng máy: {Text.Clip(scene.Narration, 40)}", FilePath = relative, ContentType = "audio/wav",
            Bytes = audio.Bytes.LongLength, Width = probe.Width, Height = probe.Height, DurationMs = probe.DurationMs, CreatedAt = now,
        });

        // Không thay giọng người thật: ở đây chỉ còn lần TTS trước đó (nếu có), endpoint đã lọc trước khi xếp việc.
        await db.VoiceTakes.Where(x => x.VideoId == payload.VideoId && x.SceneId == payload.SceneId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsSelected, false), ct);
        db.VoiceTakes.Add(new VoiceTake
        {
            Id = Guid.CreateVersion7(now), VideoId = payload.VideoId, SceneId = payload.SceneId, AssetId = assetId,
            NarrationHash = narrationHash, VoiceName = voiceName, IsSelected = true, CreatedAt = now,
        });
        await db.SaveChangesAsync(ct);

        await TtsUsageTracker.AddAsync(db, "Azure", audio.Characters, clock, ct);
        job.Report(100, "Xong");
        return null;
    }

    public static string VoiceName(string voice, double rate) => $"{voice}@{rate:0.##}";
}
