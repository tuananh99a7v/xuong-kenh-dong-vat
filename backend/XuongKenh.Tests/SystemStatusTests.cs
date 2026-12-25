using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;

namespace XuongKenh.Tests;

/// <summary>`GET /api/system/status` chỉ chủ kênh gọi được; việc Queued quá 2 phút tính là kẹt (worker
/// không chạy). Đọc tệp sao lưu thật trong `sao-luu/` (dùng chung với mọi test khác, không dọn riêng).</summary>
public class SystemStatusTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Bien_tap_vien_khong_goi_duoc_chu_kenh_goi_duoc()
    {
        var editor = await factory.CreateClientAsAsync("bien-tap-status", "MatKhauBienTapRatDai123", UserRole.Editor);
        Assert.Equal(HttpStatusCode.Forbidden, (await editor.GetAsync("/api/system/status")).StatusCode);

        var owner = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync("/api/system/status")).StatusCode);
    }

    [Fact]
    public async Task Viec_Queued_qua_2_phut_tinh_la_ket()
    {
        var client = factory.CreateClient();

        await using (var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Jobs.Add(new Job
            {
                Id = Guid.CreateVersion7(), Type = "Echo", Status = JobStatus.Queued,
                CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-5), RunAt = DateTimeOffset.UtcNow.AddMinutes(-5),
            });
            // Việc Queued mới, chưa quá 2 phút, không được tính kẹt.
            db.Jobs.Add(new Job
            {
                Id = Guid.CreateVersion7(), Type = "Echo", Status = JobStatus.Queued,
                CreatedAt = DateTimeOffset.UtcNow, RunAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        var status = await client.GetFromJsonAsync<SystemStatusDto>("/api/system/status");
        Assert.Equal(1, status!.StuckJobs);
    }

    [Fact]
    public async Task Co_doc_duoc_dung_luong_tung_loai_va_ban_sao_luu_cuoi()
    {
        var client = factory.CreateClient();
        var status = await client.GetFromJsonAsync<SystemStatusDto>("/api/system/status");

        Assert.NotNull(status);
        Assert.True(status!.FreeBytes > 0);
        // sao-luu/ của dự án đã có ít nhất một tệp .dump thật (truoc-prompt-02.dump) từ trước.
        Assert.NotNull(status.LastBackup);
        Assert.True(status.LastBackup!.Bytes > 0);
    }
}
