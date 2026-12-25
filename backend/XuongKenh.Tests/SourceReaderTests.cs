using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Services.Ai;

namespace XuongKenh.Tests;

/// <summary>Máy chủ trang nguồn giả (docs/09 mục 1): không gọi mạng thật.</summary>
public class SourceReaderTests(SourceReaderTestFactory factory) : IClassFixture<SourceReaderTestFactory>
{
    private SourceReader Reader() => factory.Services.GetRequiredService<IServiceScopeFactory>()
        .CreateAsyncScope().ServiceProvider.GetRequiredService<SourceReader>();

    private static HttpResponseMessage Html(string html) =>
        new(HttpStatusCode.OK) { Content = new StringContent(html, Encoding.UTF8, "text/html") };

    [Fact]
    public async Task Lay_tieu_de_va_doan_van_bo_menu_kich_ban_va_kieu_dang()
    {
        factory.Pages.Respond = _ => Html("""
            <html><head><title>Bạch tuộc có ba trái tim</title><style>.x{color:red}</style></head>
            <body>
              <nav>Trang chủ | Giới thiệu</nav>
              <script>alert('x')</script>
              <h1>Sự thật về bạch tuộc</h1>
              <p>Bạch tuộc có ba trái tim và máu màu xanh.</p>
              <footer>Bản quyền 2026</footer>
            </body></html>
            """);

        var pages = await Reader().ReadAsync(["https://vi.example.org/bach-tuoc"], CancellationToken.None);
        var page = pages["https://vi.example.org/bach-tuoc"];

        Assert.NotNull(page.Text);
        Assert.Contains("Bạch tuộc có ba trái tim", page.Text);
        Assert.Contains("Sự thật về bạch tuộc", page.Text);
        Assert.DoesNotContain("Trang chủ", page.Text);
        Assert.DoesNotContain("alert", page.Text);
        Assert.DoesNotContain("Bản quyền", page.Text);
    }

    [Fact]
    public async Task Trang_la_PDF_bi_tu_choi_khong_phai_chu_doc_duoc()
    {
        factory.Pages.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent([1, 2, 3]) { Headers = { ContentType = new("application/pdf") } },
        };

        var pages = await Reader().ReadAsync(["https://vi.example.org/tai-lieu.pdf"], CancellationToken.None);
        var page = pages["https://vi.example.org/tai-lieu.pdf"];

        Assert.Null(page.Text);
        Assert.Contains("PDF", page.Error);
    }

    [Fact]
    public async Task May_chu_tra_404_thi_ghi_ma_loi_khong_co_chu()
    {
        factory.Pages.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotFound);
        var pages = await Reader().ReadAsync(["https://vi.example.org/khong-thay"], CancellationToken.None);
        var page = pages["https://vi.example.org/khong-thay"];
        Assert.Null(page.Text);
        Assert.Equal(404, page.HttpStatus);
    }

    [Fact]
    public async Task Nho_7_ngay_khong_goi_lai_qua_som_het_han_thi_goi_lai()
    {
        var calls = 0;
        factory.Pages.Respond = _ => { calls++; return Html("<html><title>T</title><body><p>Nội dung lần đầu đủ dài để qua ngưỡng.</p></body></html>"); };

        var url = "https://vi.example.org/nho-7-ngay";
        await Reader().ReadAsync([url], CancellationToken.None);
        Assert.Equal(1, calls);

        // Còn trong hạn 7 ngày: không gọi lại, dùng bản nhớ.
        factory.Clock.Advance(TimeSpan.FromDays(6));
        await Reader().ReadAsync([url], CancellationToken.None);
        Assert.Equal(1, calls);

        // Quá 7 ngày: gọi lại.
        factory.Clock.Advance(TimeSpan.FromDays(2));
        await Reader().ReadAsync([url], CancellationToken.None);
        Assert.Equal(2, calls);
    }
}
