using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Security;

/// <summary>Ghi vào audit_log. Không tự SaveChanges, để dùng chung giao dịch với lệnh đang làm.</summary>
public static class AuditLogger
{
    public static void Record(AppDbContext db, TimeProvider clock, Guid? userId, string action, string target = "") =>
        db.AuditLogs.Add(new AuditLog { UserId = userId, Action = action, Target = target, CreatedAt = clock.GetUtcNow() });
}
