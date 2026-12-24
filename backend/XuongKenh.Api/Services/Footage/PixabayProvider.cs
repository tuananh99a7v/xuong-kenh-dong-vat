using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Refit;

namespace XuongKenh.Api.Services.Footage;

internal interface IPixabayApi
{
    [Get("/api/videos/")]
    Task<PixabaySearchResponse> SearchAsync([Query] string key, [Query] string? q, [Query] string? orientation,
        [Query] int page, [Query] int per_page, CancellationToken ct);

    [Get("/api/videos/")]
    Task<PixabaySearchResponse> GetAsync([Query] string key, [Query] string id, CancellationToken ct);
}

internal record PixabaySearchResponse(List<PixabayHit> Hits);
internal record PixabayHit(long Id, [property: JsonPropertyName("pageURL")] string PageURL, int Duration, string User,
    [property: JsonPropertyName("user_id")] long UserId, PixabayFiles Videos);
internal record PixabayFiles(PixabayFile? Large, PixabayFile? Medium, PixabayFile? Small, PixabayFile? Tiny);
internal record PixabayFile(string Url, int Width, int Height);

/// <summary>https://pixabay.com/api/docs/ — chỉ tìm video, 100 lượt mỗi 60 giây.</summary>
internal class PixabayProvider(IPixabayApi api, IOptions<FootageOptions> options) : IFootageProvider
{
    private readonly FootageOptions _options = options.Value;

    public string Name => "Pixabay";
    public bool IsEnabled => !string.IsNullOrWhiteSpace(_options.PixabayApiKey);

    public async Task<List<FootageItem>> FetchAsync(FootageQuery query, CancellationToken ct)
    {
        // Pixabay dùng "horizontal"/"vertical" thay vì "landscape"/"portrait".
        var orientation = query.Orientation switch { "landscape" => "horizontal", "portrait" => "vertical", _ => null };
        var response = await api.SearchAsync(_options.PixabayApiKey, query.Q, orientation, Math.Max(1, query.Page), 20, ct);
        return [.. response.Hits.Select(ToItem)];
    }

    public async Task<FootageResolved?> ResolveAsync(string externalId, CancellationToken ct)
    {
        var response = await api.GetAsync(_options.PixabayApiKey, externalId, ct);
        var hit = response.Hits.FirstOrDefault();
        if (hit is null) return null;
        var file = BestFile(hit.Videos);
        return new FootageResolved(file.Url, $"Clip Pixabay của {hit.User}", hit.User, AuthorUrl(hit), "Pixabay",
            "https://pixabay.com/service/license-summary/", hit.PageURL, false);
    }

    /// <summary>Chọn bản có cạnh ngắn từ 1080 trở lên, không có thì bản lớn nhất.</summary>
    private static PixabayFile BestFile(PixabayFiles files)
    {
        var candidates = new[] { files.Large, files.Medium, files.Small, files.Tiny }.Where(x => x is not null).Select(x => x!).ToList();
        return candidates.Where(x => Math.Min(x.Width, x.Height) >= 1080).OrderBy(x => Math.Min(x.Width, x.Height)).FirstOrDefault()
            ?? candidates.OrderByDescending(x => x.Width * x.Height).First();
    }

    private static string AuthorUrl(PixabayHit hit) => $"https://pixabay.com/users/{hit.User}-{hit.UserId}/";

    private static FootageItem ToItem(PixabayHit x)
    {
        var preview = x.Videos.Small ?? x.Videos.Tiny ?? x.Videos.Medium ?? x.Videos.Large!;
        return new FootageItem(x.Id.ToString(), $"Clip Pixabay của {x.User}", x.User, AuthorUrl(x), "Pixabay",
            "https://pixabay.com/service/license-summary/", x.PageURL, preview.Url, preview.Url, preview.Width, preview.Height, x.Duration * 1000, false);
    }
}
