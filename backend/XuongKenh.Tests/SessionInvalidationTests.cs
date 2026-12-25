using System.Net;
using System.Net.Http.Json;

namespace XuongKenh.Tests;

/// <summary>Đổi mật khẩu đổi session_stamp; phiên ở máy khác hết hiệu lực trong vòng 1 phút (thời gian
/// OnValidatePrincipal nhớ kết quả lần kiểm trước, để không phải hỏi database mỗi yêu cầu).</summary>
public class SessionInvalidationTests(AuthTestFactory factory) : IClassFixture<AuthTestFactory>
{
    [Fact]
    public async Task Doi_mat_khau_thi_phien_o_may_khac_het_hieu_luc_trong_1_phut()
    {
        var clientA = factory.CreateClient(); // "máy" vừa đổi mật khẩu
        var clientB = factory.CreateClient(); // "máy" khác, cùng một tài khoản chủ kênh

        Assert.Equal(HttpStatusCode.OK, (await clientA.GetAsync("/api/channels")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clientB.GetAsync("/api/channels")).StatusCode);

        var changePassword = await clientA.PostAsJsonAsync("/api/auth/password",
            new { currentPassword = ApiFactory.OwnerPassword, newPassword = "MatKhauMoiRatDaiVaChacChanHon123" });
        changePassword.EnsureSuccessStatusCode();

        // Vừa đổi vẫn dùng được ngay, vì cookie của chính máy này được ký lại với session_stamp mới.
        Assert.Equal(HttpStatusCode.OK, (await clientA.GetAsync("/api/channels")).StatusCode);

        // Qua mốc 1 phút: lần kiểm trước đó của clientB (session_stamp cũ) hết hạn trong bộ nhớ đệm,
        // OnValidatePrincipal phải hỏi lại database và thấy session_stamp không còn khớp.
        factory.Clock.Advance(TimeSpan.FromMinutes(1) + TimeSpan.FromSeconds(1));
        var afterOneMinute = await clientB.GetAsync("/api/channels");
        Assert.Equal(HttpStatusCode.Unauthorized, afterOneMinute.StatusCode);
    }
}
