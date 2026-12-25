// Chép từ docs/ma-mau/BaoVe.cs ngày 24/12/2026, đã chạy thử trên .NET 10.0.16.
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
