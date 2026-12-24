using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Refit;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Footage;

/// <summary>Nhớ kết quả tìm 24 giờ trong footage_searches. Hết lượt (429) thì trả bản cũ nếu còn,
/// dù đã quá 24 giờ, để không chặn người dùng chỉ vì bộ nhớ đã cũ.</summary>
public static class FootageSearchCache
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Key(string provider, FootageQuery query) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{provider}|{query.Q}|{query.Orientation}|{query.Page}")));

    public static async Task<List<FootageItem>> ExecuteAsync(
        AppDbContext db, string provider, string key, Func<Task<List<FootageItem>>> fetch, CancellationToken ct)
    {
        var cached = await db.FootageSearches.FirstOrDefaultAsync(x => x.CacheKey == key, ct);
        if (cached is not null && cached.FetchedAt > DateTimeOffset.UtcNow.AddHours(-24))
            return Deserialize(cached.Response);

        try
        {
            var items = await fetch();
            await SaveAsync(db, key, cached, items, ct);
            return items;
        }
        catch (ApiException ex) when ((int)ex.StatusCode == 429)
        {
            if (cached is not null) return Deserialize(cached.Response);
            throw new FootageRateLimitException(provider, ParseReset(ex));
        }
        catch (ApiException ex)
        {
            throw new FootageProviderException(provider, $"Kho {provider} đang lỗi, bạn thử lại sau nhé: {ex.StatusCode}");
        }
        catch (HttpRequestException)
        {
            throw new FootageProviderException(provider, $"Không nối được kho {provider}, bạn thử lại sau nhé");
        }
    }

    private static async Task SaveAsync(AppDbContext db, string key, FootageSearch? existing, List<FootageItem> items, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(items, Json);
        var now = DateTimeOffset.UtcNow;
        if (existing is null) db.FootageSearches.Add(new FootageSearch { CacheKey = key, Response = json, FetchedAt = now });
        else { existing.Response = json; existing.FetchedAt = now; }
        await db.SaveChangesAsync(ct);
    }

    private static List<FootageItem> Deserialize(string json) => JsonSerializer.Deserialize<List<FootageItem>>(json, Json)!;

    private static DateTimeOffset? ParseReset(ApiException ex)
    {
        if (!ex.Headers.TryGetValues("X-Ratelimit-Reset", out var values)) return null;
        var raw = values.FirstOrDefault();
        return long.TryParse(raw, out var unix) ? DateTimeOffset.FromUnixTimeSeconds(unix) : null;
    }
}
