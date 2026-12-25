using System.Net;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Tests;

/// <summary>prompt 18 tự kiểm mục 3: mạng nội bộ luôn bị chặn, kể cả các dải ít gặp.</summary>
public class PublicWebOnlyTests
{
    [Theory]
    [InlineData("127.0.0.1")] // loopback
    [InlineData("10.0.0.1")] // riêng lớp A
    [InlineData("172.16.0.1")] // riêng lớp B
    [InlineData("192.168.1.1")] // riêng lớp C
    [InlineData("169.254.1.1")] // link-local
    [InlineData("::1")] // loopback IPv6
    [InlineData("fc00::1")] // unique local IPv6
    public void Dia_chi_mang_noi_bo_bi_chan(string address) => Assert.False(PublicWebOnly.IsPublic(IPAddress.Parse(address)));

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("1.1.1.1")]
    public void Dia_chi_cong_khai_khong_bi_chan(string address) => Assert.True(PublicWebOnly.IsPublic(IPAddress.Parse(address)));

    [Fact]
    public async Task Goi_thang_toi_dia_chi_noi_bo_bi_chan_ngay_luc_noi_mang()
    {
        using var client = new HttpClient(PublicWebOnly.CreateHandler());
        var ex = await Record.ExceptionAsync(() => client.GetAsync("http://127.0.0.1:1/"));
        Assert.NotNull(ex);
        // Lỗi phải tới từ chính PublicWebOnly (chặn trước khi nối), không phải lỗi "connection refused" của hệ điều hành.
        var inner = ex;
        while (inner?.InnerException is not null) inner = inner.InnerException;
        Assert.Contains("mạng nội bộ", inner!.Message);
    }
}
