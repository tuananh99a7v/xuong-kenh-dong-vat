using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;

namespace XuongKenh.Tests;

/// <summary>Test với máy chủ GBIF giả, dùng hai mẫu thật đã lưu ở Mau/ (docs/09 mục 1: không gọi mạng thật).</summary>
public class SpeciesEndpointsTests(SpeciesTestFactory factory) : IClassFixture<SpeciesTestFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private readonly HttpClient client = factory.CreateClient();

    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Mau", name));

    [Fact]
    public async Task Database_moi_co_du_62_loai_tu_kho_goc_va_moi_y_goc_deu_co_loai()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Đếm loài của riêng ý gốc (Seed), không đếm tổng toàn bảng species: lớp test này dùng chung một
        // database (IClassFixture), các test khác trong lớp có thể đã tự thêm loài riêng của chúng.
        var ideasWithScientificName = await db.Ideas.AsNoTracking().Where(x => x.Origin == IdeaOrigin.Seed && x.ScientificName != "").ToListAsync();
        Assert.Equal(62, ideasWithScientificName.Count);
        Assert.All(ideasWithScientificName, x => Assert.NotNull(x.SpeciesId));
        var seedSpeciesIds = ideasWithScientificName.Select(x => x.SpeciesId).Distinct().ToList();
        Assert.Equal(62, seedSpeciesIds.Count); // mỗi ý gốc một tên khoa học khác nhau, không gộp loài nào
    }

    [Fact]
    public async Task Tao_video_tu_y_thi_lay_theo_loai_cua_y()
    {
        await using var scope = factory.Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var idea = await db.Ideas.AsNoTracking().FirstAsync(x => x.Id == "saola-1992");
        Assert.NotNull(idea.SpeciesId);

        var channelId = (await db.Channels.Select(x => x.Id).FirstAsync());
        var response = await client.PostAsJsonAsync("/api/videos", new { channelId, ideaId = idea.Id });
        response.EnsureSuccessStatusCode();
        var video = await response.Content.ReadFromJsonAsync<VideoDto>(Json);
        Assert.Equal(idea.SpeciesId, video!.SpeciesId);
    }

    [Fact]
    public async Task Them_loai_trung_ten_khoa_hoc_khong_phan_biet_hoa_thuong_bi_tu_choi()
    {
        var first = await client.PostAsJsonAsync("/api/species", new
        {
            viName = "Gấu trúc đỏ", englishName = "Red panda", scientificName = "Ailurus fulgens", lookalikes = Array.Empty<object>(),
        }, Json);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var dup = await client.PostAsJsonAsync("/api/species", new
        {
            viName = "Gấu trúc đỏ 2", englishName = "Red panda", scientificName = "AILURUS FULGENS", lookalikes = Array.Empty<object>(),
        }, Json);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }

    [Fact]
    public async Task Sua_duoc_ten_viet_ten_anh_ten_khoa_hoc_va_loai_de_nham()
    {
        var created = await client.PostAsJsonAsync("/api/species", new
        {
            viName = "Tê tê thử", englishName = "Test pangolin", scientificName = "Manis testica", lookalikes = Array.Empty<object>(),
        }, Json);
        var species = (await created.Content.ReadFromJsonAsync<SpeciesDto>(Json))!;

        var updated = await client.PutAsJsonAsync($"/api/species/{species.Id}", new
        {
            viName = "Tê tê thử (sửa)", englishName = "Test pangolin", scientificName = "Manis testica",
            lookalikes = new[] { new { name = "Tê tê vàng", howToTell = "Tê tê vàng vảy nhạt màu hơn, đuôi ngắn hơn" } },
        }, Json);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var dto = (await updated.Content.ReadFromJsonAsync<SpeciesDto>(Json))!;
        Assert.Equal("Tê tê thử (sửa)", dto.ViName);
        Assert.Single(dto.Lookalikes);
        Assert.Equal("Tê tê vàng", dto.Lookalikes[0].Name);
    }

    [Fact]
    public async Task Doi_chieu_GBIF_ten_dung_luu_dung_ma_ten_chap_nhan_va_kieu_khop()
    {
        factory.Gbif.Respond = _ => FakeHttpHandler.Json(HttpStatusCode.OK, Fixture("gbif-khop-dung.json"));
        // Đổi tên khoa học khác tên của ý gốc "saola-1992" (cũng là Pseudoryx nghetinhensis) để không đụng
        // chỉ mục duy nhất — máy chủ giả trả lời cố định theo mẫu, không quan tâm tên gửi lên thật là gì.
        var created = await client.PostAsJsonAsync("/api/species", new
        {
            viName = "Sao la (test)", englishName = "Saola", scientificName = "Pseudoryx nghetinhensis test", lookalikes = Array.Empty<object>(),
        }, Json);
        var species = (await created.Content.ReadFromJsonAsync<SpeciesDto>(Json))!;

        var matched = await client.PostAsync($"/api/species/{species.Id}/match", null);
        Assert.Equal(HttpStatusCode.OK, matched.StatusCode);
        var dto = (await matched.Content.ReadFromJsonAsync<SpeciesDto>(Json))!;
        Assert.Equal("EXACT", dto.MatchType);
        Assert.Equal("Pseudoryx nghetinhensis", dto.AcceptedName);
        Assert.NotNull(dto.CheckedAt);
    }

    [Fact]
    public async Task Khong_khop_thi_bao_NONE_khong_tu_sua_ten()
    {
        factory.Gbif.Respond = _ => FakeHttpHandler.Json(HttpStatusCode.OK, Fixture("gbif-khong-khop.json"));
        var created = await client.PostAsJsonAsync("/api/species", new
        {
            viName = "Loài gõ sai", englishName = "", scientificName = "Khonghelakhoahoc nao", lookalikes = Array.Empty<object>(),
        }, Json);
        var species = (await created.Content.ReadFromJsonAsync<SpeciesDto>(Json))!;

        var matched = await client.PostAsync($"/api/species/{species.Id}/match", null);
        var dto = (await matched.Content.ReadFromJsonAsync<SpeciesDto>(Json))!;
        Assert.Equal("NONE", dto.MatchType);
        Assert.Equal("", dto.AcceptedName);
        Assert.Equal("Loài gõ sai", dto.ViName); // không tự sửa tên của người dùng
        Assert.NotNull(dto.CheckedAt); // GBIF trả lời được (dù không khớp) nên vẫn coi là đã đối chiếu
    }

    [Fact]
    public async Task Khop_gan_dung_luu_kieu_khop_VARIANT_de_giao_dien_biet_hien_canh_bao()
    {
        factory.Gbif.Respond = _ => FakeHttpHandler.Json(HttpStatusCode.OK, Fixture("gbif-khop-gan-dung.json"));
        var created = await client.PostAsJsonAsync("/api/species", new
        {
            viName = "Sao la gõ hơi sai", englishName = "Saola", scientificName = "Pseudorys nghetinhensis", lookalikes = Array.Empty<object>(),
        }, Json);
        var species = (await created.Content.ReadFromJsonAsync<SpeciesDto>(Json))!;

        var matched = await client.PostAsync($"/api/species/{species.Id}/match", null);
        var dto = (await matched.Content.ReadFromJsonAsync<SpeciesDto>(Json))!;
        Assert.Equal("VARIANT", dto.MatchType);
        Assert.Equal("Pseudoryx nghetinhensis", dto.AcceptedName);
    }

    [Fact]
    public async Task GBIF_loi_hay_qua_luot_thi_loai_van_duoc_luu_chi_la_chua_doi_chieu()
    {
        factory.Gbif.Respond = _ => new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        var created = await client.PostAsJsonAsync("/api/species", new
        {
            viName = "Thử lỗi mạng", englishName = "", scientificName = "Testus errorus", lookalikes = Array.Empty<object>(),
        }, Json);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var species = (await created.Content.ReadFromJsonAsync<SpeciesDto>(Json))!;
        Assert.Null(species.CheckedAt);

        var matched = await client.PostAsync($"/api/species/{species.Id}/match", null);
        Assert.Equal(HttpStatusCode.OK, matched.StatusCode); // không vỡ, người dùng không thấy lỗi ồn ào
        var dto = (await matched.Content.ReadFromJsonAsync<SpeciesDto>(Json))!;
        Assert.Equal("", dto.MatchType);
        Assert.Null(dto.CheckedAt);
    }
}
