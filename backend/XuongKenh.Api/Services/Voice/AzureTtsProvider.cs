using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using Microsoft.Extensions.Options;

namespace XuongKenh.Api.Services.Voice;

public class AzureTtsOptions
{
    public string Region { get; set; } = "";
    /// <summary>Đọc từ biến môi trường AZURE_SPEECH_KEY, không ghi vào appsettings hay mã nguồn.</summary>
    public string ApiKey { get; set; } = "";
    /// <summary>Để trống thì dùng địa chỉ thật dựng từ Region; test trỏ sang máy chủ giả qua đây.</summary>
    public string BaseUrl { get; set; } = "";

    public bool IsEnabled => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(Region);

    public string ResolvedBaseUrl => string.IsNullOrEmpty(BaseUrl) ? $"https://{Region}.tts.speech.microsoft.com" : BaseUrl;
}

internal record AzureVoice(string ShortName, string DisplayName, string Locale, string Gender,
    [property: JsonPropertyName("LocalName")] string LocalName);

/// <summary>Azure Speech REST (https://learn.microsoft.com/en-au/Azure/ai-services/speech-service/rest-text-to-speech).
/// Gói F0 miễn phí 0,5 triệu ký tự mỗi tháng.</summary>
public class AzureTtsProvider(IHttpClientFactory httpClientFactory, IOptions<AzureTtsOptions> options) : ITtsProvider
{
    private readonly AzureTtsOptions _options = options.Value;

    public string Name => "Azure";
    public bool IsEnabled => _options.IsEnabled;

    public async Task<List<TtsVoiceInfo>> ListVoicesAsync(CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient("AzureTts");
        var response = await client.GetAsync("/cognitiveservices/voices/list", ct);
        await EnsureSuccessAsync(response, ct);
        var all = await response.Content.ReadFromJsonAsync<List<AzureVoice>>(cancellationToken: ct) ?? [];
        return [.. all.Where(x => x.Locale == "vi-VN").Select(x => new TtsVoiceInfo(x.ShortName, x.DisplayName, x.Locale, x.Gender))];
    }

    public async Task<TtsAudio> SynthesizeAsync(string text, string voice, double rate, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient("AzureTts");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/cognitiveservices/v1")
        {
            Content = new StringContent(BuildSsml(text, voice, rate), Encoding.UTF8, "application/ssml+xml"),
        };
        request.Headers.Add("X-Microsoft-OutputFormat", "riff-48khz-16bit-mono-pcm");
        var response = await client.SendAsync(request, ct);
        await EnsureSuccessAsync(response, ct);
        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        return new TtsAudio(bytes, text.Length);
    }

    /// <summary>Dựng bằng XElement, không ghép chuỗi, để dấu &amp;, &lt;, dấu nháy và dấu tiếng Việt trong
    /// lời đọc không làm hỏng SSML.</summary>
    private static string BuildSsml(string text, string voice, double rate)
    {
        XNamespace ns = "http://www.w3.org/2001/10/synthesis";
        var speak = new XElement(ns + "speak",
            new XAttribute("version", "1.0"),
            new XAttribute(XNamespace.Xml + "lang", "vi-VN"),
            new XElement(ns + "voice",
                new XAttribute("name", voice),
                new XElement(ns + "prosody", new XAttribute("rate", RateAttribute(rate)), text)));
        return speak.ToString(SaveOptions.DisableFormatting);
    }

    private static string RateAttribute(double rate)
    {
        var percent = Math.Round((rate - 1) * 100, 2);
        return percent switch { 0 => "0%", > 0 => $"+{percent}%", _ => $"{percent}%" };
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw new TtsUnauthorizedException("Khóa Azure không đúng hoặc sai vùng");
        if ((int)response.StatusCode == 429)
            throw new TtsRateLimitException("Azure Speech hết lượt, bạn thử lại sau nhé");
        var body = await response.Content.ReadAsStringAsync(ct);
        throw new InvalidOperationException($"Azure Speech lỗi {(int)response.StatusCode}: {(body.Length > 300 ? body[..300] : body)}");
    }
}
