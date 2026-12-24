using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Refit;

namespace XuongKenh.Api.Services.Footage;

internal interface ICommonsApi
{
    [Get("/w/api.php?action=query&format=json&generator=search&gsrnamespace=6&prop=imageinfo&iiprop=url|size|mime|extmetadata")]
    Task<CommonsResponse> SearchAsync([Query] string gsrsearch, [Query] int gsrlimit, [Query] int gsroffset, CancellationToken ct);

    [Get("/w/api.php?action=query&format=json&prop=imageinfo&iiprop=url|size|mime|extmetadata")]
    Task<CommonsResponse> GetAsync([Query] string pageids, CancellationToken ct);
}

internal record CommonsResponse(CommonsQuery? Query);
internal record CommonsQuery([property: JsonPropertyName("pages")] Dictionary<string, CommonsPage>? Pages);
internal record CommonsPage([property: JsonPropertyName("pageid")] long PageId, string Title, List<CommonsImageInfo>? Imageinfo);
internal record CommonsImageInfo(string Url, string? Thumburl, int Width, int Height, string Mime, Dictionary<string, CommonsMetaValue>? Extmetadata);
internal record CommonsMetaValue(JsonElement Value);

/// <summary>MediaWiki API của Wikimedia Commons. Không cần khóa, nhưng phải gửi User-Agent có tên app.
/// Chỉ giữ CC0, phạm vi công cộng, CC BY, CC BY-SA; giấy phép khác hoặc không đọc được thì loại.</summary>
internal partial class CommonsProvider(ICommonsApi api) : IFootageProvider
{
    public string Name => "Commons";
    public bool IsEnabled => true;

    public async Task<List<FootageItem>> FetchAsync(FootageQuery query, CancellationToken ct)
    {
        var response = await api.SearchAsync(query.Q, 25, Math.Max(0, (query.Page - 1) * 25), ct);
        List<FootageItem> items = [];
        if (response.Query?.Pages is not { } pages) return items;
        foreach (var page in pages.Values)
        {
            var info = page.Imageinfo?.FirstOrDefault();
            if (info is null) continue;
            var license = ReadLicense(info);
            if (license is null) continue;
            items.Add(ToItem(page, info, license.Value));
        }
        return items;
    }

    public async Task<FootageResolved?> ResolveAsync(string externalId, CancellationToken ct)
    {
        CommonsResponse response;
        try
        {
            response = await api.GetAsync(externalId, ct);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        var page = response.Query?.Pages?.Values.FirstOrDefault();
        var info = page?.Imageinfo?.FirstOrDefault();
        if (page is null || info is null) return null;
        var license = ReadLicense(info);
        if (license is null) return null;
        var (author, authorUrl) = ReadAuthor(info);
        return new FootageResolved(info.Url, Title(page.Title), author, authorUrl, license.Value.Name, license.Value.Url,
            $"https://commons.wikimedia.org/wiki/{Uri.EscapeDataString(page.Title)}", info.Mime.StartsWith("image/", StringComparison.Ordinal));
    }

    private static FootageItem ToItem(CommonsPage page, CommonsImageInfo info, (string Name, string Url) license)
    {
        var (author, authorUrl) = ReadAuthor(info);
        var isImage = info.Mime.StartsWith("image/", StringComparison.Ordinal);
        return new FootageItem(page.PageId.ToString(), Title(page.Title), author, authorUrl, license.Name, license.Url,
            $"https://commons.wikimedia.org/wiki/{Uri.EscapeDataString(page.Title)}", info.Thumburl ?? info.Url, info.Thumburl ?? info.Url,
            info.Width, info.Height, null, isImage);
    }

    private static string Title(string pageTitle) => pageTitle.StartsWith("File:", StringComparison.Ordinal) ? pageTitle["File:".Length..] : pageTitle;

    /// <summary>Chỉ giữ CC0, phạm vi công cộng, CC BY, CC BY-SA. Giấy phép lạ hoặc thiếu trả về null để loại kết quả.</summary>
    private static (string Name, string Url)? ReadLicense(CommonsImageInfo info)
    {
        if (info.Extmetadata is null) return null;
        var shortName = MetaText(info.Extmetadata, "LicenseShortName");
        var url = MetaText(info.Extmetadata, "LicenseUrl") ?? "";
        if (shortName is null) return null;

        if (shortName.Contains("CC0", StringComparison.OrdinalIgnoreCase) || shortName.Contains("public domain", StringComparison.OrdinalIgnoreCase))
            return ("Phạm vi công cộng", url);
        if (shortName.Contains("BY-SA", StringComparison.OrdinalIgnoreCase)) return ("CC BY-SA", url);
        if (Regex.IsMatch(shortName, @"\bCC[\s-]?BY\b", RegexOptions.IgnoreCase)) return ("CC BY", url);
        return null;
    }

    private static (string Author, string AuthorUrl) ReadAuthor(CommonsImageInfo info)
    {
        var raw = MetaText(info.Extmetadata, "Artist") ?? "";
        var stripped = StripHtml().Replace(raw, "").Trim();
        var decoded = WebUtility.HtmlDecode(stripped);
        // Artist thường là một thẻ <a href="...">Tên</a>: lấy lại href làm link tác giả.
        var hrefMatch = Regex.Match(raw, @"href=""([^""]+)""");
        var href = hrefMatch.Success ? hrefMatch.Groups[1].Value : "";
        if (href.StartsWith("//", StringComparison.Ordinal)) href = "https:" + href;
        return (decoded.Length > 0 ? decoded : "Không rõ tác giả", href);
    }

    private static string? MetaText(Dictionary<string, CommonsMetaValue>? meta, string key)
    {
        if (meta is null || !meta.TryGetValue(key, out var value)) return null;
        return value.Value.ValueKind == JsonValueKind.String ? value.Value.GetString() : value.Value.ToString();
    }

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex StripHtml();
}
