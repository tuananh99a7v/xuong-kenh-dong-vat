using System.Threading.RateLimiting;

namespace XuongKenh.Api.Services.Security;

/// <summary>Đếm lần đăng nhập sai bằng PartitionedRateLimiter (RateLimiter có sẵn của .NET), riêng theo tên và
/// theo địa chỉ IP, cửa sổ trượt mặc định 5 phút. Chỉ lần sai mới tiêu permit; đăng nhập đúng không đụng bộ
/// đếm, permit tự đầy lại khi qua cửa sổ, không cần dọn tay. Bộ đếm này dùng chung đồng hồ thật của hệ điều
/// hành (các lớp *RateLimiterOptions của .NET chưa cho đổi sang TimeProvider), không theo quy ước TimeProvider
/// của dự án; hai tham số dưới đây chỉ để test thu nhỏ cửa sổ, không dùng khi chạy thật.</summary>
public class LoginAttempts(int maxFailures = 5, TimeSpan? window = null)
{
    private readonly PartitionedRateLimiter<string> limiter = PartitionedRateLimiter.Create<string, string>(key =>
        RateLimitPartition.GetSlidingWindowLimiter(key, _ => new SlidingWindowRateLimiterOptions
        {
            PermitLimit = maxFailures,
            Window = window ?? TimeSpan.FromMinutes(5),
            SegmentsPerWindow = 5,
            QueueLimit = 0,
        }));

    public bool IsBlocked(string username, string ip) => Remaining(UserKey(username)) <= 0 || Remaining(IpKey(ip)) <= 0;

    public void RecordFailure(string username, string ip)
    {
        limiter.AttemptAcquire(UserKey(username)).Dispose();
        limiter.AttemptAcquire(IpKey(ip)).Dispose();
    }

    private long Remaining(string key) => limiter.GetStatistics(key)?.CurrentAvailablePermits ?? maxFailures;

    private static string UserKey(string username) => $"user:{username}";
    private static string IpKey(string ip) => $"ip:{ip}";
}
