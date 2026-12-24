namespace XuongKenh.Api.Services.Footage;

/// <param name="Orientation">"landscape" hoặc "portrait", để trống thì không lọc.</param>
public record FootageQuery(string Q, string? Orientation, int Page);

/// <summary>Một kết quả tìm, đã quy về cùng một dạng dù đến từ kho nào.</summary>
public record FootageItem(
    string ExternalId, string Title, string Author, string AuthorUrl, string License, string LicenseUrl,
    string SourceUrl, string PreviewUrl, string ThumbUrl, int Width, int Height, int? DurationMs, bool IsImage);

/// <summary>Đủ thông tin để tải tệp thật về, máy chủ tự hỏi lại kho bằng externalId chứ không nhận
/// đường dẫn tệp từ trình duyệt.</summary>
public record FootageResolved(
    string DownloadUrl, string Title, string Author, string AuthorUrl, string License, string LicenseUrl, string SourceUrl, bool IsImage);

/// <summary>Kho báo hết lượt tìm (429). ResetAt lấy từ X-Ratelimit-Reset nếu kho có gửi.</summary>
public class FootageRateLimitException(string provider, DateTimeOffset? resetAt)
    : Exception($"Kho {provider} hết lượt tìm, bạn thử lại sau nhé")
{
    public string Provider { get; } = provider;
    public DateTimeOffset? ResetAt { get; } = resetAt;
}

/// <summary>Kho trả lỗi khác 429 (500, mất mạng...), không phải lỗi của người dùng.</summary>
public class FootageProviderException(string provider, string message) : Exception(message)
{
    public string Provider { get; } = provider;
}
