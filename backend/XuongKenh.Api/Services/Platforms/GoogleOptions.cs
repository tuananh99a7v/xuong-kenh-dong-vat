namespace XuongKenh.Api.Services.Platforms;

/// <summary>Địa chỉ gốc để test trỏ sang máy chủ giả; khóa đọc từ biến môi trường, không ghi vào appsettings.
/// Địa chỉ gọi về ghi cứng (docs/08 mục 4), không tự suy ra từ yêu cầu đang gọi — phải khớp y hệt địa chỉ
/// đã đăng ký với Google.</summary>
public class GoogleOptions
{
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string AuthorizeUrl { get; set; } = "https://accounts.google.com/o/oauth2/v2/auth";
    public string OAuthBaseUrl { get; set; } = "https://oauth2.googleapis.com";
    public string DataApiBaseUrl { get; set; } = "https://www.googleapis.com";
    public string AnalyticsBaseUrl { get; set; } = "https://youtubeanalytics.googleapis.com";
    public string RedirectUri { get; set; } = "http://localhost:8080/api/accounts/youTube/callback";

    /// <summary>Bội số 256 KiB theo đúng yêu cầu của giao thức tải lên nối tiếp (trừ đoạn cuối). Test thu
    /// nhỏ lại để không phải dựng tệp giả nhiều MB mới thấy được việc tải nhiều đoạn.</summary>
    public int UploadChunkBytes { get; set; } = 256 * 1024 * 32; // 8 MiB
}
