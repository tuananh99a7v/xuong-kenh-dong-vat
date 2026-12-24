using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace XuongKenh.Tests;

/// <summary>Chạy API thật với một database riêng, tạo mới mỗi lần và xóa khi test xong.</summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string AdminConnectionString = "Host=localhost;Port=5433;Database=xuong_kenh;Username=xuong_kenh;Password=xuong_kenh_dev";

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

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await using var admin = new NpgsqlConnection(AdminConnectionString);
        await admin.OpenAsync();
        await new NpgsqlCommand($"DROP DATABASE IF EXISTS {DatabaseName} WITH (FORCE)", admin).ExecuteNonQueryAsync();
    }
}
