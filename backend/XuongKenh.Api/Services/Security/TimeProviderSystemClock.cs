using Microsoft.Extensions.Internal;

namespace XuongKenh.Api.Services.Security;

/// <summary>Cầu nối để IMemoryCache (vẫn dùng ISystemClock cũ) lấy giờ từ TimeProvider đã đăng ký theo
/// quy ước của dự án, để test điều khiển được đồng hồ của bộ nhớ đệm phiên đăng nhập.</summary>
public sealed class TimeProviderSystemClock(TimeProvider timeProvider) : ISystemClock
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();
}
