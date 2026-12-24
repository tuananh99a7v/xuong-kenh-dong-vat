using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Refit;

namespace XuongKenh.Api.Services.Footage;

internal interface IPexelsApi
{
    [Get("/videos/search")]
    Task<PexelsSearchResponse> SearchAsync([Header("Authorization")] string apiKey,
        [Query] string query, [Query] string? orientation, [Query] int page, [Query] int per_page, CancellationToken ct);

    [Get("/videos/videos/{id}")]
    Task<PexelsVideo> GetAsync([Header("Authorization")] string apiKey, long id, CancellationToken ct);
}

internal record PexelsSearchResponse(List<PexelsVideo> Videos);
/// <param name="User">Pexels đôi khi trả tệp không có tác giả (tài khoản kho đã xóa), User null trong trường hợp đó.</param>
internal record PexelsVideo(long Id, int Width, int Height, int Duration, string Url, string? Image, PexelsUser? User,
    [property: JsonPropertyName("video_files")] List<PexelsFile>? VideoFiles);
internal record PexelsUser(string Name, string Url);
internal record PexelsFile(string Link, int? Width, int? Height, string Quality);

/// <summary>https://www.pexels.com/api/documentation/ — chỉ tìm video, 200 lượt mỗi giờ.</summary>
internal class PexelsProvider(IPexelsApi api, IOptions<FootageOptions> options) : IFootageProvider
{
    private readonly FootageOptions _options = options.Value;

    public string Name => "Pexels";
    public bool IsEnabled => !string.IsNullOrWhiteSpace(_options.PexelsApiKey);

    public async Task<List<FootageItem>> FetchAsync(FootageQuery query, CancellationToken ct)
    {
        var response = await api.SearchAsync(_options.PexelsApiKey, query.Q, query.Orientation, Math.Max(1, query.Page), 20, ct);
        return [.. response.Videos.Select(ToItem)];
    }

    public async Task<FootageResolved?> ResolveAsync(string externalId, CancellationToken ct)
    {
        if (!long.TryParse(externalId, out var id)) return null;
        PexelsVideo video;
        try
        {
            video = await api.GetAsync(_options.PexelsApiKey, id, ct);
        }
        catch (ApiException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
        var file = BestFile(video);
        if (file is null) return null;
        return new FootageResolved(file, "Clip Pexels", video.User?.Name ?? "", video.User?.Url ?? "", "Pexels",
            "https://www.pexels.com/license/", video.Url, false);
    }

    /// <summary>Chọn bản có cạnh ngắn từ 1080 trở lên, không có thì bản lớn nhất. Null khi kho không kèm tệp nào.</summary>
    private static string? BestFile(PexelsVideo video)
    {
        var withSize = (video.VideoFiles ?? []).Where(x => x.Width is not null && x.Height is not null).ToList();
        if (withSize.Count == 0) return null;
        var hd = withSize.Where(x => Math.Min(x.Width!.Value, x.Height!.Value) >= 1080).OrderBy(x => Math.Min(x.Width!.Value, x.Height!.Value)).FirstOrDefault();
        return (hd ?? withSize.OrderByDescending(x => x.Width!.Value * x.Height!.Value).First()).Link;
    }

    private static FootageItem ToItem(PexelsVideo x)
    {
        var author = x.User?.Name ?? "";
        var preview = x.Image ?? "";
        return new FootageItem(x.Id.ToString(), $"Clip Pexels của {(author.Length > 0 ? author : "ai đó")}", author, x.User?.Url ?? "",
            "Pexels", "https://www.pexels.com/license/", x.Url, preview, preview, x.Width, x.Height, x.Duration * 1000, false);
    }
}
