using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Render;

/// <summary>Một clip gắn vào cảnh, kèm đủ thông tin của tệp đứng sau để tính vấn đề.</summary>
public record PlanClip(int InMs, int? DurationMs, MediaKind AssetKind, MediaStatus AssetStatus, int? AssetDurationMs, string AssetLicense);

/// <summary>Một cảnh để tính, không đụng FFmpeg.</summary>
public record PlanScene(Guid SceneId, string Narration, int? SelectedVoiceMs, MediaStatus? VoiceStatus, bool VoiceStale, List<PlanClip> Clips);

public record EditSceneResult(Guid SceneId, int VoiceMs, int Frames, List<string> Problems, bool Blocking);

/// <summary>Từ video, giọng đang chọn, clip và thiết lập, tính số khung mỗi cảnh và các vấn đề. Không đụng FFmpeg.</summary>
public static class EditPlanner
{
    public static (List<EditSceneResult> Scenes, int TotalMs, bool CanRender) Build(IReadOnlyList<PlanScene> scenes, int pauseMs)
    {
        List<EditSceneResult> results = [];
        var canRender = true;

        foreach (var scene in scenes)
        {
            List<string> problems = [];
            var blocking = false;
            var hasNarration = scene.Narration.Trim().Length > 0;
            var voiceMs = 0;
            int frames;

            if (hasNarration)
            {
                if (scene.SelectedVoiceMs is null)
                {
                    problems.Add("Cảnh có lời mà chưa có giọng");
                    blocking = true;
                    frames = 1;
                }
                else
                {
                    voiceMs = scene.SelectedVoiceMs.Value;
                    frames = Subtitles.FramesFor(voiceMs, pauseMs);
                    if (scene.VoiceStatus == MediaStatus.Failed)
                    {
                        problems.Add("Giọng của cảnh lỗi, bạn thu lại nhé");
                        blocking = true;
                    }
                    if (scene.VoiceStale) problems.Add("Lời đã đổi sau khi thu");
                }
            }
            else if (scene.Clips.Count > 0)
            {
                var totalMs = scene.Clips.Sum(c => c.DurationMs ?? 2000);
                frames = Math.Max(1, (int)Math.Round(totalMs * Subtitles.Fps / 1000.0));
            }
            else
            {
                frames = 1;
            }

            if (scene.Clips.Count == 0)
            {
                problems.Add("Cảnh chưa có clip");
                blocking = true;
            }
            else
            {
                var sceneMs = Subtitles.ToMs(frames);
                var explicitTotal = scene.Clips.Where(c => c.DurationMs is not null).Sum(c => c.DurationMs!.Value);
                var remainder = Math.Max(0, sceneMs - explicitTotal);
                foreach (var clip in scene.Clips)
                {
                    if (clip.AssetStatus != MediaStatus.Ready)
                    {
                        problems.Add("Clip chưa sẵn sàng");
                        blocking = true;
                    }
                    if (clip.AssetKind != MediaKind.Image && clip.AssetDurationMs is { } assetMs)
                    {
                        if (clip.InMs >= assetMs)
                        {
                            problems.Add("Điểm bắt đầu nằm sau cuối clip");
                            blocking = true;
                        }
                        else
                        {
                            var effectiveMs = clip.DurationMs ?? remainder;
                            if (assetMs - clip.InMs < effectiveMs) problems.Add("Clip ngắn hơn cảnh");
                        }
                    }
                    if (clip.AssetLicense.Length == 0) problems.Add("Clip không có giấy phép");
                }
            }

            if (blocking) canRender = false;
            results.Add(new EditSceneResult(scene.SceneId, voiceMs, frames, problems, blocking));
        }

        var totalMs2 = Subtitles.ToMs(results.Sum(x => x.Frames));
        return (results, totalMs2, canRender);
    }

    /// <summary>Tối đa một clip để trống duration_ms trong một cảnh, và phải đứng cuối.</summary>
    public static bool ValidClipOrder(IReadOnlyList<int?> durationsInOrder)
    {
        var emptyCount = durationsInOrder.Count(x => x is null);
        if (emptyCount > 1) return false;
        if (emptyCount == 1 && durationsInOrder[^1] is not null) return false;
        return true;
    }

    /// <summary>Số khung của từng clip trong một cảnh, cộng lại đúng bằng số khung của cảnh (để Segment và
    /// Final luôn khớp nhau). Clip cuối hấp thụ phần dư, giống cách EditPlanner tính "Clip ngắn hơn cảnh".</summary>
    public static List<int> ClipFrames(int sceneFrames, IReadOnlyList<int?> durationsMsInOrder)
    {
        var n = durationsMsInOrder.Count;
        List<int> frames = new(n);
        var remaining = sceneFrames;
        for (var i = 0; i < n; i++)
        {
            var isLast = i == n - 1;
            int f;
            if (isLast)
            {
                f = Math.Max(1, remaining);
            }
            else
            {
                var ms = durationsMsInOrder[i] ?? 2000;
                var raw = (int)Math.Round(ms * Subtitles.Fps / 1000.0);
                f = Math.Clamp(raw, 1, Math.Max(1, remaining - (n - i - 1)));
            }
            frames.Add(f);
            remaining -= f;
        }
        return frames;
    }
}
