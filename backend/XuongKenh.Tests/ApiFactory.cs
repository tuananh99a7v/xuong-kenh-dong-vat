using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Tests;

/// <summary>Chạy API thật với một database riêng, tạo mới mỗi lần và xóa khi test xong. `CreateClient()` tự
/// tạo một chủ kênh và đăng nhập sẵn, để gần 60 test có từ trước prompt 10 không phải sửa gì cả — test riêng
/// cho việc đăng nhập (chưa đăng nhập, sai vai trò...) gọi CreateAnonymousClient()/CreateClientAsAsync().</summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string AdminConnectionString = "Host=localhost;Port=5433;Database=xuong_kenh;Username=xuong_kenh;Password=xuong_kenh_dev";
    public const string OwnerUsername = "chu-kenh-test";
    public const string OwnerPassword = "MatKhauThuNghiemRatDai12345!";

    // Mỗi instance một tên riêng: các lớp test chạy song song không giẫm lên database của nhau.
    private readonly string databaseName = $"xuong_kenh_test_{Guid.NewGuid():N}";
    protected virtual string DatabaseName => databaseName;
    private string TestConnectionString => $"Host=localhost;Port=5433;Database={DatabaseName};Username=xuong_kenh;Password=xuong_kenh_dev";

    public async Task InitializeAsync()
    {
        await using var admin = new NpgsqlConnection(AdminConnectionString);
        await admin.OpenAsync();
        await new NpgsqlCommand($"DROP DATABASE IF EXISTS {DatabaseName} WITH (FORCE)", admin).ExecuteNonQueryAsync();
        await new NpgsqlCommand($"CREATE DATABASE {DatabaseName}", admin).ExecuteNonQueryAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default", TestConnectionString);
    }

    // ConfigureClient là điểm mở rộng virtual duy nhất, nhưng gửi được một yêu cầu thật ngay trong đó thì
    // framework sau đó gán HttpClient.BaseAddress sẽ vỡ ("already started a request"). Vì vậy đăng nhập bằng
    // MỘT client tạm riêng (qua Server.CreateClient(), TestServer lúc này đã dựng xong), rồi chỉ chép cookie
    // kết quả sang client thật — client thật chưa gửi gì nên framework gán BaseAddress sau đó vẫn bình thường.
    private bool skipAutoLogin;

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        if (skipAutoLogin) return;
        var cookie = SeedOwnerAndLoginAsync(OwnerUsername, OwnerPassword, UserRole.Owner).GetAwaiter().GetResult();
        client.DefaultRequestHeaders.Add("Cookie", cookie);
    }

    /// <summary>Client chưa đăng nhập, dùng cho test về chính chuyện đăng nhập/chặn đường dẫn.</summary>
    public HttpClient CreateAnonymousClient()
    {
        skipAutoLogin = true;
        try { return CreateClient(); }
        finally { skipAutoLogin = false; }
    }

    /// <summary>Client đăng nhập với một người dùng mới (vai trò tùy chọn), không đụng tới chủ kênh mặc định.</summary>
    public async Task<HttpClient> CreateClientAsAsync(string username, string password, UserRole role)
    {
        skipAutoLogin = true;
        HttpClient client;
        try { client = CreateClient(); }
        finally { skipAutoLogin = false; }
        var cookie = await SeedOwnerAndLoginAsync(username, password, role);
        client.DefaultRequestHeaders.Add("Cookie", cookie);
        return client;
    }

    private async Task<string> SeedOwnerAndLoginAsync(string username, string password, UserRole role)
    {
        await using (var scope = Services.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (!await db.Users.AnyAsync(x => x.Username == username))
            {
                var user = new User
                {
                    Id = Guid.CreateVersion7(), Username = username, DisplayName = username, Role = role,
                    SessionStamp = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow,
                };
                user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
                db.Users.Add(user);
                await db.SaveChangesAsync();
            }
        }

        using var loginClient = Server.CreateClient();
        var response = await loginClient.PostAsJsonAsync("/api/auth/login", new { username, password });
        response.EnsureSuccessStatusCode();
        var setCookie = response.Headers.GetValues("Set-Cookie").First();
        return setCookie.Split(';')[0]; // chỉ cần "tên=giá trị", bỏ Path/HttpOnly/SameSite.
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await using var admin = new NpgsqlConnection(AdminConnectionString);
        await admin.OpenAsync();
        await new NpgsqlCommand($"DROP DATABASE IF EXISTS {DatabaseName} WITH (FORCE)", admin).ExecuteNonQueryAsync();
    }
}
