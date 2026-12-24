using System.Net;

namespace XuongKenh.Tests;

/// <summary>Máy chủ giả cho kho cảnh ngoài: không mở cổng mạng thật, chỉ chặn ngay ở HttpMessageHandler.</summary>
public sealed class FakeHttpHandler : HttpMessageHandler
{
    public int Calls { get; private set; }
    public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Calls++;
        var response = Respond(request);
        // HttpClient tự gán RequestMessage trên đường dây thật; handler giả này phải tự làm thay.
        response.RequestMessage ??= request;
        return Task.FromResult(response);
    }

    public static HttpResponseMessage Json(HttpStatusCode status, string body)
    {
        var response = new HttpResponseMessage(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
        return response;
    }
}
