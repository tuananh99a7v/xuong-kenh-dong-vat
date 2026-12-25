using System.Text;
using System.Text.Json;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Ai;

public record NameSuggestion(string Name, string Intro);

/// <summary>Chưa kiểm tra gì, nguyên văn câu trả lời của Claude — AiEndpoints tự đối chiếu lại.</summary>
public record ClaimAnswer(Guid SceneId, string Text, string SourceUrl, string Quote, Verdict Verdict, string Note);

public record ScriptAnswer(List<Scene> Scenes, string Caption, string Tags, string Facts, List<SourceRef> Sources);

/// <summary>Đọc JSON trong câu trả lời của Claude. Trường nào sai kiểu thì bỏ qua, không tin tuyệt đối.</summary>
public static class AiAnswers
{
    public static ScriptAnswer? Script(string answer)
    {
        if (Find(answer, x => x.ValueKind == JsonValueKind.Object && x.TryGetProperty("scenes", out var s) && s.ValueKind == JsonValueKind.Array) is not { } root)
            return null;

        var scenes = root.GetProperty("scenes").EnumerateArray()
            .Select(x => new Scene
            {
                Id = Guid.CreateVersion7(),
                Narration = Str(x, "narration", 600),
                OnScreenText = Str(x, "onScreenText", 120),
                Footage = Str(x, "footage", 300),
                Keyword = Str(x, "keyword", 80),
            })
            .Where(x => x.Narration.Length > 0).Take(20).ToList();
        return scenes.Count < 3
            ? null
            : new ScriptAnswer(scenes, Str(root, "caption", 600), Str(root, "tags", 200), Str(root, "facts", 3000), Sources(root));
    }

    public static List<string> Hooks(string answer) =>
        Find(answer, x => x.ValueKind == JsonValueKind.Array && x.GetArrayLength() > 0 && x[0].ValueKind == JsonValueKind.String) is { } root
            ? [.. root.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => Text.Clip(x.GetString(), 160)).Where(x => x.Length > 0).Take(5)]
            : [];

    /// <summary>Tối đa 3 nhận xét cho báo cáo tuần (prompt 20 mục 6).</summary>
    public static List<string> Report(string answer) =>
        Find(answer, x => x.ValueKind == JsonValueKind.Array && x.GetArrayLength() > 0 && x[0].ValueKind == JsonValueKind.String) is { } root
            ? [.. root.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => Text.Clip(x.GetString(), 300)).Where(x => x.Length > 0).Take(3)]
            : [];

    public static List<NameSuggestion> Names(string answer) =>
        Find(answer, IsObjectArray("name")) is { } root
            ? [.. root.EnumerateArray().Select(x => new NameSuggestion(Str(x, "name", 60), Str(x, "intro", 120))).Where(x => x.Name.Length > 0).Take(8)]
            : [];

    /// <summary>Máy chủ tự đối chiếu lại quote/verdict sau (AiEndpoints), không tin nguyên văn câu trả lời.</summary>
    public static List<ClaimAnswer>? Claims(string answer)
    {
        if (Find(answer, IsObjectArray("sceneId")) is not { } root) return null;
        List<ClaimAnswer> claims = [];
        foreach (var x in root.EnumerateArray().Take(80))
        {
            if (!Guid.TryParse(Str(x, "sceneId", 40), out var sceneId)) continue;
            var text = Str(x, "text", 500);
            if (text.Length == 0) continue;
            claims.Add(new ClaimAnswer(sceneId, text, Text.HttpUrl(Str(x, "sourceUrl", 500)), Str(x, "quote", 2000),
                ParseVerdict(Str(x, "verdict", 20)), Str(x, "note", 300)));
        }
        return claims;
    }

    private static Verdict ParseVerdict(string value) => Enum.TryParse<Verdict>(value, ignoreCase: true, out var v) ? v : Verdict.Missing;

    /// <summary>Ý không có nguồn hoặc thiếu dữ kiện bị loại. Null nghĩa là không đọc được câu trả lời.</summary>
    public static List<Idea>? Ideas(string answer, DateTimeOffset now)
    {
        if (Find(answer, x => IsObjectArray("hook")(x) || (x.ValueKind == JsonValueKind.Array && x.GetArrayLength() == 0)) is not { } root) return null;

        List<Idea> ideas = [];
        foreach (var x in root.EnumerateArray().Take(6))
        {
            var idea = new Idea
            {
                Id = Endpoints.IdeaEndpoints.NewId(),
                Hook = Str(x, "hook", 160),
                Animal = Str(x, "animal", 80),
                Fact = Str(x, "fact", 1200),
                Caution = Str(x, "caution", 600),
                Group = Known(Str(x, "group", 20), Catalog.Groups, Catalog.DefaultGroup),
                Format = Known(Str(x, "format", 20), Catalog.Formats, Catalog.DefaultFormat),
                Keywords = Strings(x, "keywords", 60, 3),
                Sources = Sources(x),
                Origin = IdeaOrigin.Claude,
                IsChecked = false,
                CreatedAt = now.AddMilliseconds(-ideas.Count),
            };
            if (idea.Hook.Length > 0 && idea.Fact.Length > 0 && idea.Sources.Count > 0) ideas.Add(idea);
        }
        return ideas;
    }

    private static Func<JsonElement, bool> IsObjectArray(string property) => x =>
        x.ValueKind == JsonValueKind.Array && x.GetArrayLength() > 0 && x[0].ValueKind == JsonValueKind.Object && x[0].TryGetProperty(property, out _);

    /// <summary>Tìm khối JSON đầu tiên đúng dạng, kể cả khi có lời dẫn hoặc dấu ``` bao quanh.</summary>
    private static JsonElement? Find(string answer, Func<JsonElement, bool> accept)
    {
        for (var i = answer.IndexOfAny(['{', '[']); i >= 0; i = answer.IndexOfAny(['{', '['], i + 1))
        {
            try
            {
                var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(answer[i..]));
                if (!JsonDocument.TryParseValue(ref reader, out var document)) continue;
                using (document)
                    if (accept(document.RootElement)) return document.RootElement.Clone();
            }
            catch (JsonException)
            {
                // Không phải JSON, thử vị trí sau.
            }
        }
        return null;
    }

    private static string Str(JsonElement x, string name, int max) =>
        x.ValueKind == JsonValueKind.Object && x.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? Text.Clip(value.GetString(), max)
            : "";

    private static List<string> Strings(JsonElement x, string name, int max, int take) =>
        x.ValueKind == JsonValueKind.Object && x.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Where(y => y.ValueKind == JsonValueKind.String).Select(y => Text.Clip(y.GetString(), max)).Where(y => y.Length > 0).Take(take)]
            : [];

    private static List<SourceRef> Sources(JsonElement x) =>
        x.TryGetProperty("sources", out var list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Select(y => new SourceRef { Name = Str(y, "name", 160), Url = Text.HttpUrl(Str(y, "url", 1000)) }).Where(y => y.Url.Length > 0).Take(5)]
            : [];

    private static string Known(string value, string[] allowed, string fallback) => allowed.Contains(value) ? value : fallback;
}
