namespace XuongKenh.Api.Services.Footage;

/// <summary>Địa chỉ gốc để test trỏ sang máy chủ giả; khóa đọc từ biến môi trường, không ghi vào appsettings.</summary>
public class FootageOptions
{
    public string PexelsBaseUrl { get; set; } = "https://api.pexels.com";
    public string PexelsApiKey { get; set; } = "";

    public string PixabayBaseUrl { get; set; } = "https://pixabay.com";
    public string PixabayApiKey { get; set; } = "";

    public string CommonsBaseUrl { get; set; } = "https://commons.wikimedia.org";

    /// <summary>Tên app, không kèm thông tin cá nhân, theo yêu cầu User-Agent của Wikimedia.</summary>
    public string UserAgent { get; set; } = "XuongKenhDongVat/1.0 (app lam video dong vat; khong lien he ca nhan)";
}
