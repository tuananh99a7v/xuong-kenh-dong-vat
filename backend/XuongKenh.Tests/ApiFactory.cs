using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;

namespace XuongKenh.Tests;

/// <summary>Chạy API thật với một database riêng, tạo mới mỗi lần và xóa khi test xong.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string AdminConnectionString = "Host=localhost;Port=5433;Database=xuong_kenh;Username=xuong_kenh;Password=xuong_kenh_dev";
    private const string TestConnectionString = "Host=localhost;Port=5433;Database=xuong_kenh_test;Username=xuong_kenh;Password=xuong_kenh_dev";

    public async Task InitializeAsync()
    {
        await using var admin = new NpgsqlConnection(AdminConnectionString);
        await admin.OpenAsync();
        await new NpgsqlCommand("DROP DATABASE IF EXISTS xuong_kenh_test WITH (FORCE)", admin).ExecuteNonQueryAsync();
        await new NpgsqlCommand("CREATE DATABASE xuong_kenh_test", admin).ExecuteNonQueryAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Default", TestConnectionString);

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await using var admin = new NpgsqlConnection(AdminConnectionString);
        await admin.OpenAsync();
        await new NpgsqlCommand("DROP DATABASE IF EXISTS xuong_kenh_test WITH (FORCE)", admin).ExecuteNonQueryAsync();
    }
}
