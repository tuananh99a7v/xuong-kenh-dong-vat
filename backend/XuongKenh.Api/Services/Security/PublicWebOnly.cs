// Chép từ docs/ma-mau/BaoVe.cs ngày 24/12/2026, đã chạy thử trên .NET 10.0.16.
using System.Net;
using System.Net.Sockets;

namespace XuongKenh.Api.Services.Security;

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
