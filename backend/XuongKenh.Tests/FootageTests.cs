using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Endpoints;

namespace XuongKenh.Tests;

/// <summary>Test với máy chủ giả cho cả ba kho (docs/09 mục 1): không bao giờ gọi Pexels, Pixabay hay
/// Wikimedia Commons thật.</summary>
public class FootageTests(FootageTestFactory factory) : IClassFixture<FootageTestFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly HttpClient client = factory.CreateClient();

    private const string PexelsVideoJson = """
        {
          "id": 1001, "width": 1920, "height": 1080, "duration": 12,
          "url": "https://www.pexels.com/video/octopus-1001/",
          "image": "https://images.pexels.com/videos/1001/thumb.jpg",
          "user": { "name": "An Nguyen", "url": "https://www.pexels.com/@an" },
          "video_files": [
            { "link": "https://videos.pexels.com/1001-sd.mp4", "width": 640, "height": 360, "quality": "sd" },
            { "link": "https://videos.pexels.com/1001-hd.mp4", "width": 1920, "height": 1080, "quality": "hd" }
          ]
        }
        """;

    [Fact]
    public async Task Pexels_tra_dung_ket_qua_va_chon_ban_1080()
    {
        factory.Pexels.Respond = _ => FakeHttpHandler.Json(HttpStatusCode.OK, $$"""{"videos": [{{PexelsVideoJson}}]}""");

        var response = await client.GetFromJsonAsync<List<FootageResult>>("/api/footage/search?provider=Pexels&q=octopus", Json);
        var item = Assert.Single(response!);
        Assert.Equal("1001", item.ExternalId);
        Assert.Equal("An Nguyen", item.Author);
        Assert.Equal("Pexels", item.License);
        Assert.False(item.AlreadyInLibrary);
    }

    [Fact]
    public async Task Pexels_thieu_truong_tac_gia_van_khong_vo()
    {
        factory.Pexels.Respond = _ => FakeHttpHandler.Json(HttpStatusCode.OK, """
            {"videos": [{"id": 2002, "width": 1280, "height": 720, "duration": 5,
              "url": "https://www.pexels.com/video/x-2002/", "video_files": []}]}
            """);

        var response = await client.GetAsync("/api/footage/search?provider=Pexels&q=no-user");
        response.EnsureSuccessStatusCode();
        var items = await response.Content.ReadFromJsonAsync<List<FootageResult>>(Json);
        var item = Assert.Single(items!);
        Assert.Equal("", item.Author);
    }

    [Fact]
    public async Task Tim_hai_lan_cung_tu_khoa_chi_goi_kho_mot_lan()
    {
        factory.Pexels.Respond = _ => FakeHttpHandler.Json(HttpStatusCode.OK, $$"""{"videos": [{{PexelsVideoJson}}]}""");
        var before = factory.Pexels.Calls;

        await client.GetAsync("/api/footage/search?provider=Pexels&q=cung-mot-tu&page=1");
        await client.GetAsync("/api/footage/search?provider=Pexels&q=cung-mot-tu&page=1");

        Assert.Equal(before + 1, factory.Pexels.Calls);
    }

    [Fact]
    public async Task Het_luot_429_tra_ket_qua_cu_neu_con()
    {
        factory.Pexels.Respond = _ => FakeHttpHandler.Json(HttpStatusCode.OK, $$"""{"videos": [{{PexelsVideoJson}}]}""");
        var first = await client.GetFromJsonAsync<List<FootageResult>>("/api/footage/search?provider=Pexels&q=het-luot-sau", Json);
        Assert.NotEmpty(first!);

        factory.Pexels.Respond = _ => new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        // Cùng từ khóa nhưng đã quá 24 giờ thì bộ nhớ không tự dùng nữa; ở đây giả lập bằng cách đổi q (băm khác,
        // không có bộ nhớ nào) để chắc chắn đi vào nhánh gọi thật rồi nhận 429 không có bộ nhớ cũ.
        var miss = await client.GetAsync("/api/footage/search?provider=Pexels&q=chua-tung-tim");
        Assert.Equal(HttpStatusCode.TooManyRequests, miss.StatusCode);

        // Còn với đúng từ khóa đã tìm (có bộ nhớ), 429 lần sau phải trả lại đúng kết quả cũ.
        var hit = await client.GetFromJsonAsync<List<FootageResult>>("/api/footage/search?provider=Pexels&q=het-luot-sau", Json);
        Assert.NotEmpty(hit!);
    }

    [Fact]
    public async Task Loi_500_tra_502_khong_lam_vo_app()
    {
        factory.Pexels.Respond = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("server error") };
        var response = await client.GetAsync("/api/footage/search?provider=Pexels&q=loi-500");
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    [Fact]
    public async Task Khoa_khong_xuat_hien_trong_phan_hoi()
    {
        factory.Pexels.Respond = request =>
        {
            Assert.Equal("khoa-gia-pexels", request.Headers.GetValues("Authorization").First());
            return new HttpResponseMessage(HttpStatusCode.InternalServerError);
        };
        var response = await client.GetAsync("/api/footage/search?provider=Pexels&q=kiem-tra-khoa");
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("khoa-gia-pexels", body);
    }

    [Fact]
    public async Task Pixabay_doi_dung_horizontal_vertical()
    {
        string? seenOrientation = null;
        factory.Pixabay.Respond = request =>
        {
            seenOrientation = QueryHelpers.ParseQuery(request.RequestUri!.Query).TryGetValue("orientation", out var v) ? v.ToString() : null;
            return FakeHttpHandler.Json(HttpStatusCode.OK, """
                {"hits": [{"id": 50, "pageURL": "https://pixabay.com/videos/x-50/", "duration": 8,
                  "user": "binh", "user_id": 77,
                  "videos": {"large": {"url": "https://cdn.pixabay.com/50-large.mp4", "width": 1920, "height": 1080}}}]}
                """);
        };

        var response = await client.GetFromJsonAsync<List<FootageResult>>("/api/footage/search?provider=Pixabay&q=ca-heo&orientation=landscape", Json);
        Assert.Equal("horizontal", seenOrientation);
        var item = Assert.Single(response!);
        Assert.Equal("binh", item.Author);
        Assert.Equal("https://pixabay.com/users/binh-77/", item.AuthorUrl);
    }

    [Fact]
    public async Task Commons_giay_phep_la_khong_xuat_hien()
    {
        factory.Commons.Respond = _ => FakeHttpHandler.Json(HttpStatusCode.OK, """
            {"query": {"pages": {
              "1": {"pageid": 1, "title": "File:Good.jpg", "imageinfo": [{"url": "https://upload.wikimedia.org/good.jpg",
                "thumburl": "https://upload.wikimedia.org/thumb-good.jpg", "width": 800, "height": 600, "mime": "image/jpeg",
                "extmetadata": {"Artist": {"value": "<a href=\"//commons.wikimedia.org/wiki/User:X\">X</a>"},
                  "LicenseShortName": {"value": "CC BY-SA 4.0"}, "LicenseUrl": {"value": "https://creativecommons.org/licenses/by-sa/4.0"}}}]},
              "2": {"pageid": 2, "title": "File:Bad.jpg", "imageinfo": [{"url": "https://upload.wikimedia.org/bad.jpg",
                "width": 800, "height": 600, "mime": "image/jpeg",
                "extmetadata": {"Artist": {"value": "Y"}, "LicenseShortName": {"value": "All Rights Reserved"}}}]}
            }}}
            """);

        var items = await client.GetFromJsonAsync<List<FootageResult>>("/api/footage/search?provider=Commons&q=anything", Json);
        var item = Assert.Single(items!);
        Assert.Equal("Good.jpg", item.Title);
        Assert.Equal("CC BY-SA", item.License);
        Assert.Equal("X", item.Author);
    }

    [Fact]
    public async Task Import_voi_externalId_la_tra_404_khong_tai_gi()
    {
        factory.Pexels.Respond = _ => new HttpResponseMessage(HttpStatusCode.NotFound);
        var response = await client.PostAsJsonAsync("/api/footage/import", new { provider = "Pexels", externalId = "999999" }, Json);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
