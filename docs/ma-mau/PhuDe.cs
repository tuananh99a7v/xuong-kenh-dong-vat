// Mẫu đã chạy thử ngày 24/12/2026 trên .NET 10.0.16. Đích: backend/XuongKenh.Api/Services/Render/Subtitles.cs
using System.Text;
using System.Text.RegularExpressions;

namespace XuongKenh.Api.Services.Render;

/// <summary>Một cảnh đã biết thời lượng. Mọi mốc thời gian tính bằng khung hình để không lệch dần.</summary>
/// <param name="VoiceMs">Độ dài giọng đọc của cảnh, 0 nếu cảnh không có lời.</param>
/// <param name="Frames">Tổng số khung hình của cảnh, gồm cả đoạn nghỉ sau lời đọc.</param>
public record TimedScene(string Narration, string OnScreenText, int VoiceMs, int Frames);

public record Cue(int StartMs, int EndMs, string Text);

public static partial class Subtitles
{
    public const int Fps = 30;
    private const int MaxSyllables = 7;
    private const int MaxChars = 34;

    public static int FramesFor(int voiceMs, int pauseMs) =>
        Math.Max(1, (int)Math.Ceiling((voiceMs + pauseMs) * Fps / 1000.0));

    public static int ToMs(int frames) => (int)Math.Round(frames * 1000.0 / Fps);

    /// <summary>Đếm số tiếng, cùng cách với countSyllables ở giao diện: mỗi chữ số là một tiếng.</summary>
    public static int CountSyllables(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Sum(word => word.Count(char.IsAsciiDigit) is > 0 and var digits ? digits : word.Any(char.IsLetter) ? 1 : 0);

    /// <summary>
    /// Chia lời đọc thành các dòng phụ đề, chia thời gian theo số tiếng.
    /// Tiếng Việt đơn âm nên cách này khớp giọng đọc mà không cần nhận dạng tiếng nói.
    /// </summary>
    public static List<Cue> Build(IReadOnlyList<TimedScene> scenes)
    {
        List<Cue> cues = [];
        var startFrame = 0;
        foreach (var scene in scenes)
        {
            var sceneMs = ToMs(startFrame);
            startFrame += scene.Frames;
            if (scene.VoiceMs <= 0) continue;

            var lines = Split(scene.Narration);
            var weights = lines.Select(Weight).ToArray();
            var total = weights.Sum();
            if (total <= 0) continue;

            var before = 0.0;
            for (var i = 0; i < lines.Count; i++)
            {
                var from = sceneMs + (int)Math.Round(scene.VoiceMs * before / total);
                before += weights[i];
                var to = sceneMs + (int)Math.Round(scene.VoiceMs * before / total);
                cues.Add(new Cue(from, to, lines[i]));
            }
        }
        return cues;
    }

    /// <summary>Ngắt ở dấu câu trước, đoạn nào còn dài mới chia đều theo số tiếng.</summary>
    public static List<string> Split(string narration)
    {
        List<string> result = [];
        foreach (var phrase in PhraseEnd().Split(narration.Trim()).Select(x => x.Trim()).Where(x => x.Length > 0))
        {
            var words = phrase.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var parts = Math.Max(
                (int)Math.Ceiling(CountSyllables(phrase) / (double)MaxSyllables),
                (int)Math.Ceiling(phrase.Length / (double)MaxChars));
            parts = Math.Clamp(parts, 1, words.Length);
            string[] lines;
            do
            {
                lines = [.. Enumerable.Range(0, parts).Select(i =>
                    string.Join(' ', words[(words.Length * i / parts)..(words.Length * (i + 1) / parts)]))];
            } while (lines.Any(x => x.Length > MaxChars) && parts++ < words.Length);
            result.AddRange(lines);
        }
        return result;
    }

    // Dấu câu làm người đọc nghỉ một chút, nên tính thêm vào dòng đứng trước.
    private static double Weight(string line) =>
        CountSyllables(line) + (line[^1] switch { '.' or '!' or '?' or '…' => 1.0, ',' or ';' or ':' => 0.5, _ => 0 });

    public static string ToSrt(IReadOnlyList<Cue> cues) =>
        string.Concat(cues.Select((c, i) => $"{i + 1}\n{SrtTime(c.StartMs)} --> {SrtTime(c.EndMs)}\n{c.Text}\n\n"));

    /// <summary>Tệp ASS cho bộ lọc "ass" của FFmpeg: phụ đề ở dưới, chữ nhấn mạnh ở trên.</summary>
    public static string ToAss(IReadOnlyList<TimedScene> scenes, IReadOnlyList<Cue> cues, string font = "Be Vietnam Pro")
    {
        var ass = new StringBuilder($"""
            [Script Info]
            ScriptType: v4.00+
            PlayResX: 1080
            PlayResY: 1920
            WrapStyle: 0
            ScaledBorderAndShadow: yes

            [V4+ Styles]
            Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
            Style: PhuDe,{font},80,&H00FFFFFF,&H00FFFFFF,&H00141414,&H80000000,-1,0,0,0,100,100,0,0,1,5,1,2,90,150,470,1
            Style: Nhan,{font},92,&H0066C8FF,&H00FFFFFF,&H00141414,&H80000000,-1,0,0,0,100,100,0,0,1,6,1,8,90,90,250,1

            [Events]
            Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text

            """.ReplaceLineEndings("\n"));

        var frame = 0;
        foreach (var scene in scenes)
        {
            if (scene.OnScreenText.Trim().Length > 0)
                ass.Append($"Dialogue: 0,{AssTime(ToMs(frame))},{AssTime(ToMs(frame + scene.Frames))},Nhan,,0,0,0,,{Escape(scene.OnScreenText)}\n");
            frame += scene.Frames;
        }
        foreach (var cue in cues)
            ass.Append($"Dialogue: 1,{AssTime(cue.StartMs)},{AssTime(cue.EndMs)},PhuDe,,0,0,0,,{Escape(cue.Text)}\n");
        return ass.ToString();
    }

    // Dấu { } và \ là lệnh của ASS, người dùng gõ vào thì phải bỏ để không phá định dạng.
    private static string Escape(string text) =>
        text.Replace("\\", "").Replace("{", "(").Replace("}", ")").ReplaceLineEndings(" ").Trim();

    private static string SrtTime(int ms) => TimeSpan.FromMilliseconds(ms).ToString(@"hh\:mm\:ss\,fff");
    private static string AssTime(int ms) => TimeSpan.FromMilliseconds(Math.Round(ms / 10.0) * 10).ToString(@"h\:mm\:ss\.ff");

    // Không cắt giữa số như 13.560 hay 2,5 vì sau dấu phải có khoảng trắng.
    [GeneratedRegex(@"(?<=[.!?…,;:])\s+")]
    private static partial Regex PhraseEnd();
}
