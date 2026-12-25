using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Platforms;

/// <summary>Tải lên nối tiếp của YouTube Data API v3 (docs/07 mục 1): tạo phiên, gửi từng đoạn kèm
/// Content-Range, đứt giữa chừng thì hỏi lại đã nhận tới đâu rồi gửi tiếp đúng chỗ đó.</summary>
internal class YouTubePublisher(IHttpClientFactory httpClientFactory) : IVideoPublisher
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Platform Platform => Platform.YouTube;

    private HttpClient Client => httpClientFactory.CreateClient("YouTubeData");

    public async Task<string> CreateUploadSessionAsync(string accessToken, VideoMetadata metadata, long fileSizeBytes, CancellationToken ct)
    {
        var body = new
        {
            snippet = new { title = metadata.Title, description = metadata.Description, tags = metadata.Tags, categoryId = "15" },
            status = new
            {
                privacyStatus = metadata.PrivacyStatus,
                publishAt = metadata.PublishAt?.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                selfDeclaredMadeForKids = metadata.MadeForKids,
                containsSyntheticMedia = metadata.SyntheticMedia,
                hasPaidProductPlacement = metadata.PaidPromotion,
            },
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "/upload/youtube/v3/videos?uploadType=resumable&part=snippet,status")
        {
            Content = JsonContent.Create(body, options: Json),
        };
        request.Headers.Add("X-Upload-Content-Type", "video/mp4");
        request.Headers.Add("X-Upload-Content-Length", fileSizeBytes.ToString());
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await Client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return response.Headers.Location?.ToString()
            ?? throw new InvalidOperationException("YouTube không trả địa chỉ phiên tải lên (thiếu header Location)");
    }

    public async Task<ChunkUploadResult> UploadChunkAsync(string accessToken, string uploadUrl, byte[] chunk, long offset, long totalSize, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, uploadUrl) { Content = new ByteArrayContent(chunk) };
        request.Content.Headers.ContentRange = new ContentRangeHeaderValue(offset, offset + chunk.Length - 1, totalSize);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await Client.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.RequestEntityTooLarge || (int)response.StatusCode == 308)
            return new ChunkUploadResult(false, null);

        response.EnsureSuccessStatusCode();
        var video = await response.Content.ReadFromJsonAsync<YouTubeVideoResource>(Json, ct);
        return new ChunkUploadResult(true, video?.Id);
    }

    public async Task<ResumeInfo> QueryResumeAsync(string accessToken, string uploadUrl, long totalSize, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, uploadUrl) { Content = new ByteArrayContent([]) };
        request.Content.Headers.ContentRange = new ContentRangeHeaderValue(totalSize) { Unit = "bytes" };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await Client.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound || response.StatusCode == HttpStatusCode.Gone)
            return new ResumeInfo(SessionExpired: true, ReceivedBytes: 0, ExternalId: null);

        if ((int)response.StatusCode == 308)
        {
            var range = response.Content.Headers.ContentRange ?? ParseRangeHeader(response);
            var received = range?.To is { } to ? to + 1 : 0;
            return new ResumeInfo(SessionExpired: false, ReceivedBytes: received, ExternalId: null);
        }

        response.EnsureSuccessStatusCode();
        var video = await response.Content.ReadFromJsonAsync<YouTubeVideoResource>(Json, ct);
        return new ResumeInfo(SessionExpired: false, ReceivedBytes: totalSize, ExternalId: video?.Id);
    }

    public async Task<RemoteVideoStatus?> GetStatusAsync(string accessToken, string externalId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/youtube/v3/videos?part=snippet,status&id={externalId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await Client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        var list = await response.Content.ReadFromJsonAsync<YouTubeVideoListResponse>(Json, ct);
        var item = list?.Items.FirstOrDefault();
        return item is null ? null : new RemoteVideoStatus(item.Status.PrivacyStatus, item.Status.UploadStatus, item.Snippet?.PublishedAt);
    }

    public async Task SetPrivateNoScheduleAsync(string accessToken, string externalId, CancellationToken ct)
    {
        var body = new { id = externalId, status = new { privacyStatus = "private" } };
        using var request = new HttpRequestMessage(HttpMethod.Put, "/youtube/v3/videos?part=status") { Content = JsonContent.Create(body, options: Json) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await Client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>.NET không phân tích "Range: bytes=0-N" (không có "/total") thành ContentRangeHeaderValue;
    /// YouTube trả đúng dạng này cho phản hồi 308 nên phải tự đọc.</summary>
    private static ContentRangeHeaderValue? ParseRangeHeader(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Range", out var values)) return null;
        var value = values.FirstOrDefault();
        var part = value?.Split('=').ElementAtOrDefault(1);
        var bounds = part?.Split('-');
        if (bounds is not [{ } fromText, { } toText] || !long.TryParse(fromText, out var from) || !long.TryParse(toText, out var to)) return null;
        return new ContentRangeHeaderValue(from, to);
    }
}

internal record YouTubeVideoResource(string Id, YouTubeVideoStatusPart Status, YouTubeVideoSnippetPart? Snippet = null);
internal record YouTubeVideoStatusPart([property: JsonPropertyName("privacyStatus")] string PrivacyStatus, [property: JsonPropertyName("uploadStatus")] string UploadStatus);
public record YouTubeVideoSnippetPart([property: JsonPropertyName("publishedAt")] DateTimeOffset? PublishedAt);
internal record YouTubeVideoListResponse(List<YouTubeVideoResource> Items);
