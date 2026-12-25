using System.Net;
using System.Net.Http.Json;

namespace XuongKenh.Tests;

/// <summary>Giả giao thức tải lên nối tiếp của YouTube Data API v3: nhớ đã nhận tới byte nào cho mỗi phiên,
/// trả 308 cho đoạn chưa xong, body kèm id khi xong, 404 khi phiên "hết hạn" (ForgetSession).</summary>
public sealed class FakeYouTubeServer
{
    public int CreateSessionCalls { get; private set; }
    public int ChunkCalls { get; private set; }
    public string VideoPrivacyStatus { get; set; } = "private";
    public string VideoUploadStatus { get; set; } = "processed";
    public string? CreatedVideoId { get; private set; }
    /// <summary>snippet.publishedAt trả về khi hỏi trạng thái — null là YouTube chưa gắn giờ công khai.</summary>
    public DateTimeOffset? VideoPublishedAt { get; set; }

    /// <summary>Gọi lần kế tiếp (tạo phiên hoặc gửi đoạn) sẽ trả lỗi này thay vì xử lý bình thường, rồi tự
    /// xóa cờ — mô phỏng một lần mất mạng/máy chủ lỗi.</summary>
    public HttpStatusCode? FailNextWith { get; set; }

    /// <summary>Đúng lần gửi đoạn thứ N (đếm từ 1) sẽ lỗi — xác định rõ ràng theo số thứ tự, không phải
    /// canh giờ, vì job nền chạy thật và không đoán trước được lúc nào chunk thứ mấy tới nơi.</summary>
    public int? FailOnChunkNumber { get; set; }

    private readonly Dictionary<string, long> receivedBySession = [];
    private readonly HashSet<string> expiredSessions = [];
    private int sessionCounter;

    public Func<HttpRequestMessage, HttpResponseMessage>? Respond { get; set; }

    /// <summary>Dùng chung một máy chủ giả cho mọi test trong lớp (IClassFixture); gọi ở đầu mỗi test để
    /// không thấy số đếm/trạng thái sót lại từ test chạy trước.</summary>
    public void Reset()
    {
        CreateSessionCalls = 0;
        ChunkCalls = 0;
        VideoPrivacyStatus = "private";
        VideoUploadStatus = "processed";
        CreatedVideoId = null;
        VideoPublishedAt = null;
        FailNextWith = null;
        FailOnChunkNumber = null;
        Respond = null;
        receivedBySession.Clear();
        expiredSessions.Clear();
    }

    public HttpResponseMessage Handle(HttpRequestMessage request) => Respond is not null ? Respond(request) : HandleDefault(request);

    /// <summary>Xử lý mặc định, bỏ qua Respond — dùng khi chính Respond muốn xem qua rồi mới chuyển tiếp
    /// cho xử lý thường (gọi lại Handle ở đó sẽ đệ quy vô tận vì Respond vẫn đang được gán).</summary>
    public HttpResponseMessage HandleDefault(HttpRequestMessage request)
    {
        var path = request.RequestUri!.AbsolutePath;

        if (request.Method == HttpMethod.Post && path.EndsWith("/upload/youtube/v3/videos", StringComparison.Ordinal))
            return HandleCreateSession(request);

        if (request.Method == HttpMethod.Put && path.StartsWith("/upload/session/", StringComparison.Ordinal))
            return HandlePut(request);

        if (request.Method == HttpMethod.Get && path.EndsWith("/youtube/v3/videos", StringComparison.Ordinal))
            return HandleGetStatus();

        if (request.Method == HttpMethod.Put && path.EndsWith("/youtube/v3/videos", StringComparison.Ordinal))
        {
            VideoPrivacyStatus = "private";
            return FakeHttpHandler.Json(HttpStatusCode.OK, """{"id":"ignored"}""");
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    public void ForgetSession(string uploadUrl) => expiredSessions.Add(SessionIdOf(uploadUrl));

    private HttpResponseMessage HandleCreateSession(HttpRequestMessage request)
    {
        CreateSessionCalls++;
        if (TakeFailure() is { } status) return new HttpResponseMessage(status);

        var sessionId = $"s{++sessionCounter}";
        receivedBySession[sessionId] = 0;
        var response = new HttpResponseMessage(HttpStatusCode.OK);
        response.Headers.Location = new Uri($"https://www.googleapis.com/upload/session/{sessionId}");
        return response;
    }

    private HttpResponseMessage HandlePut(HttpRequestMessage request)
    {
        var sessionId = SessionIdOf(request.RequestUri!.ToString());
        if (expiredSessions.Contains(sessionId)) return new HttpResponseMessage(HttpStatusCode.NotFound);

        var range = request.Content!.Headers.ContentRange!;
        var totalSize = range.Length!.Value;
        var received = receivedBySession.GetValueOrDefault(sessionId);

        if (range.From is null)
        {
            // Hỏi lại tiến độ (Content-Range: bytes */total), không gửi byte nào.
            if (received >= totalSize)
            {
                CreatedVideoId ??= $"v{sessionId}";
                return VideoResource(CreatedVideoId);
            }
            var probe = new HttpResponseMessage((HttpStatusCode)308);
            probe.Headers.Add("Range", $"bytes=0-{received - 1}");
            return probe;
        }

        ChunkCalls++;
        // Cập nhật đã nhận TRƯỚC khi mô phỏng lỗi: giống thật, máy chủ có thể đã nhận đủ byte nhưng phản
        // hồi "đã xong" lại không tới nơi (mất mạng ngay lúc đó) — lần hỏi lại sau vẫn phải thấy đã đủ.
        received = range.To!.Value + 1;
        receivedBySession[sessionId] = received;
        if (TakeFailure() is { } status) return new HttpResponseMessage(status);
        if (FailOnChunkNumber == ChunkCalls)
        {
            FailOnChunkNumber = null;
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        }

        if (received < totalSize)
        {
            var resp = new HttpResponseMessage((HttpStatusCode)308);
            resp.Headers.Add("Range", $"bytes=0-{received - 1}");
            return resp;
        }

        CreatedVideoId ??= $"v{sessionId}";
        return VideoResource(CreatedVideoId);
    }

    private HttpResponseMessage HandleGetStatus()
    {
        var publishedAt = VideoPublishedAt is { } at ? $"\"{at:yyyy-MM-ddTHH:mm:ssZ}\"" : "null";
        var body = $$$"""{"items":[{"id":"{{{CreatedVideoId}}}","snippet":{"publishedAt":{{{publishedAt}}}},"status":{"privacyStatus":"{{{VideoPrivacyStatus}}}","uploadStatus":"{{{VideoUploadStatus}}}"}}]}""";
        return FakeHttpHandler.Json(HttpStatusCode.OK, body);
    }

    private HttpResponseMessage VideoResource(string id) =>
        FakeHttpHandler.Json(HttpStatusCode.OK, $$$"""{"id":"{{{id}}}","status":{"privacyStatus":"{{{VideoPrivacyStatus}}}","uploadStatus":"{{{VideoUploadStatus}}}"}}""");

    private HttpStatusCode? TakeFailure()
    {
        if (FailNextWith is not { } status) return null;
        FailNextWith = null;
        return status;
    }

    private static string SessionIdOf(string uploadUrl) => uploadUrl.Split('/').Last();
}
