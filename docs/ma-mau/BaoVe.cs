// Mẫu đã chạy thử ngày 24/12/2026 trên .NET 10.0.16. Chép từng lớp vào đúng chỗ prompt chỉ.
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace XuongKenh.Api.Services.Security;

/// <summary>Chặn trang lạ gửi lệnh ghi bằng cookie của bạn: Origin phải trùng với địa chỉ đang mở.</summary>
public static class SameOrigin
{
    public static bool IsAllowed(HttpRequest request)
    {
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method)) return true;
        var origin = request.Headers.Origin.ToString();
        // Không có Origin là lệnh gọi từ chương trình, không phải từ trình duyệt.
        if (origin.Length == 0) return true;
        return Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            && string.Equals(uri.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Dùng cho mọi địa chỉ do người dùng hoặc AI đưa vào mà máy chủ sẽ tự mở.
/// Kiểm tra ngay lúc nối mạng, sau khi đã tra tên miền, nên đổi DNS giữa chừng hay chuyển hướng cũng không lọt vào mạng nội bộ.
/// </summary>
public static class PublicWebOnly
{
    public static HttpMessageHandler CreateHandler() => new SocketsHttpHandler
    {
        MaxAutomaticRedirections = 5,
        UseProxy = false,
        ConnectTimeout = TimeSpan.FromSeconds(10),
        ConnectCallback = async (context, ct) =>
        {
            var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
            var address = addresses.FirstOrDefault(IsPublic)
                ?? throw new HttpRequestException("Địa chỉ này nằm trong mạng nội bộ nên không mở");
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        },
    };

    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return false;
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            return !(address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6UniqueLocal || address.IsIPv6Multicast
                || address.Equals(IPAddress.IPv6Any));
        var b = address.GetAddressBytes();
        return !(b[0] is 0 or 10 or 127 or >= 224
            || b[0] == 100 && b[1] is >= 64 and <= 127
            || b[0] == 169 && b[1] == 254
            || b[0] == 172 && b[1] is >= 16 and <= 31
            || b[0] == 192 && b[1] == 168
            || b[0] == 192 && b[1] == 0 && b[2] == 0
            || b[0] == 198 && b[1] is 18 or 19);
    }
}

/// <summary>Mã PKCE. TikTok bản desktop yêu cầu dạng hex, Google theo chuẩn chung là base64url.</summary>
public static class Pkce
{
    public static string NewVerifier() => Base64Url(RandomNumberGenerator.GetBytes(48));
    public static string ChallengeForGoogle(string verifier) => Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
    public static string ChallengeForTikTok(string verifier) => Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
    private static string Base64Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>Câu trích có thật trong trang không. Bỏ qua khác biệt về khoảng trắng, dấu ngoặc, dấu câu và chữ hoa.</summary>
public static class Quotes
{
    private const int MinLength = 20;

    public static bool IsIn(string pageText, string quote)
    {
        // AI hay nối hai đoạn bằng dấu ba chấm, nên tìm từng đoạn theo đúng thứ tự.
        var parts = quote.Split(["...", "…", "[...]"], StringSplitOptions.RemoveEmptyEntries).Select(Normalize).Where(x => x.Length > 0).ToArray();
        if (parts.Sum(x => x.Length) < MinLength) return false;
        var page = Normalize(pageText);
        var from = 0;
        foreach (var part in parts)
        {
            var at = page.IndexOf(part, from, StringComparison.Ordinal);
            if (at < 0) return false;
            from = at + part.Length;
        }
        return true;
    }

    private static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormKC))
        {
            if (char.IsLetterOrDigit(c) || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) result.Append(char.ToLowerInvariant(c));
            else if (result.Length > 0 && result[^1] != ' ') result.Append(' ');
        }
        return result.ToString().Trim();
    }
}
