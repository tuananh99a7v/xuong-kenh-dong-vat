using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Platforms;

public record OAuthTokens(string AccessToken, string? RefreshToken, DateTimeOffset AccessExpiresAt, DateTimeOffset? RefreshExpiresAt, List<string> GrantedScopes);

public record PlatformChannel(string ExternalId, string DisplayName);

/// <summary>Khóa đã hết hạn và nền tảng từ chối gia hạn (ví dụ người dùng tự thu hồi quyền ở phía họ).
/// Tài khoản chuyển sang NeedsLogin, phải nối lại từ đầu.</summary>
public class PlatformNeedsLoginException(string message) : Exception(message);

/// <summary>Một nền tảng đăng/đọc số liệu (YouTube ở prompt này, TikTok ở prompt 15). Chỉ lo phần OAuth và
/// gọi API nền tảng, không đụng database — việc lưu khóa, gia hạn, khóa tranh chấp nằm ở PlatformTokenService.</summary>
public interface IPlatformAuth
{
    Platform Platform { get; }
    /// <summary>Quyền bắt buộc phải có đủ sau khi người dùng đồng ý, thiếu một quyền nào cũng từ chối nối.</summary>
    List<string> RequiredScopes { get; }
    /// <summary>Ghi cứng trong cấu hình, phải khớp y hệt địa chỉ đã đăng ký với nền tảng (docs/08 mục 4).</summary>
    string RedirectUri { get; }

    string ComputeCodeChallenge(string codeVerifier);
    string BuildAuthorizeUrl(string state, string codeChallenge, string redirectUri);
    Task<OAuthTokens> ExchangeCodeAsync(string code, string codeVerifier, string redirectUri, CancellationToken ct);
    Task<OAuthTokens> RefreshAsync(string refreshToken, CancellationToken ct);
    Task RevokeAsync(string accessToken, CancellationToken ct);
    /// <summary>Null khi tài khoản không có kênh nào (ví dụ Brand Account không hiện ra, hoặc chưa tạo kênh).</summary>
    Task<PlatformChannel?> GetChannelAsync(string accessToken, CancellationToken ct);
}
