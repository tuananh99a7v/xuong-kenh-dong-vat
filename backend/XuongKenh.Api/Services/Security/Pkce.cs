using System.Security.Cryptography;
using System.Text;

namespace XuongKenh.Api.Services.Security;

/// <summary>Mã PKCE. TikTok bản desktop yêu cầu dạng hex, Google theo chuẩn chung là base64url.
/// Chép từ docs/ma-mau/BaoVe.cs, đã chạy thử.</summary>
public static class Pkce
{
    public static string NewVerifier() => Base64Url(RandomNumberGenerator.GetBytes(48));
    public static string ChallengeForGoogle(string verifier) => Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
    public static string ChallengeForTikTok(string verifier) => Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
    private static string Base64Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
