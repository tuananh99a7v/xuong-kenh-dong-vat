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
    public string RedirectUri { get; set; } = "http://localhost:8080/api/accounts/youTube/callback";
}
