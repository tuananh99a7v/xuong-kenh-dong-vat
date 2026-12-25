using AngleSharp;
using AngleSharp.Dom;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Ai;

/// <param name="Text">Null khi không đọc được (lỗi mạng, chặn máy đọc, PDF...), xem <paramref name="Error"/>.</param>
public record SourcePageResult(string Url, string? Text, int HttpStatus, string? Error);

/// <summary>Mở các trang nguồn của video để đối chiếu lời đọc (prompt 18). Chỉ mở bằng PublicWebOnly, nhớ
/// 7 ngày kể cả khi đọc lỗi — trang chặn máy đọc hay là PDF sẽ không tự dưng đổi, đọc lại mỗi lần vô ích.</summary>
public class SourceReader(AppDbContext db, IHttpClientFactory httpClientFactory, TimeProvider clock, ILogger<SourceReader> logger)
{
    private const int MaxConcurrent = 4;
    private const long MaxBytes = 5 * 1024 * 1024;
    private static readonly TimeSpan PerPageTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan CacheFor = TimeSpan.FromDays(7);

    public async Task<Dictionary<string, SourcePageResult>> ReadAsync(List<string> urls, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var distinct = urls.Where(x => x.Length > 0).Distinct().ToList();
        if (distinct.Count == 0) return [];

        var cutoff = now - CacheFor;
        var cached = await db.SourcePages.AsNoTracking().Where(x => distinct.Contains(x.Url) && x.FetchedAt > cutoff).ToListAsync(ct);
        var results = cached.ToDictionary(x => x.Url, ToResult);
        var toFetch = distinct.Where(x => !results.ContainsKey(x)).ToList();
        if (toFetch.Count == 0) return results;

        using var gate = new SemaphoreSlim(MaxConcurrent);
        var fetched = await Task.WhenAll(toFetch.Select(async url =>
        {
            await gate.WaitAsync(ct);
            try
            {
                return await FetchOneAsync(url, ct);
            }
            finally
            {
                gate.Release();
            }
        }));

        // Dòng cũ đã hết hạn 7 ngày vẫn còn trong bảng (chỉ là bị WHERE lọc ra ở trên), phải tìm lại rồi sửa
        // tại chỗ — thêm mới đè lên dòng đã có vỡ khóa chính.
        var existing = await db.SourcePages.Where(x => toFetch.Contains(x.Url)).ToDictionaryAsync(x => x.Url, ct);
        foreach (var r in fetched)
        {
            results[r.Url] = r;
            if (existing.TryGetValue(r.Url, out var row))
            {
                row.Text = r.Text ?? "";
                row.HttpStatus = r.HttpStatus;
                row.FetchedAt = now;
            }
            else
            {
                db.SourcePages.Add(new SourcePage { Url = r.Url, Title = "", Text = r.Text ?? "", HttpStatus = r.HttpStatus, FetchedAt = now });
            }
        }
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Hai yêu cầu kiểm chứng cùng lúc cùng một trang: trang kia đã lưu trước, không sao, dùng bản đó.
        }
        return results;
    }

    /// <summary>Đọc một trang không qua cache, dùng khi bạn tự dán chữ cho trang không đọc tự động được
    /// (PUT /api/source-pages) — ghi đè bất kể còn hạn 7 ngày hay không.</summary>
    public async Task SavePastedAsync(string url, string text, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var existing = await db.SourcePages.FirstOrDefaultAsync(x => x.Url == url, ct);
        if (existing is null) db.SourcePages.Add(new SourcePage { Url = url, Title = "", Text = text, HttpStatus = 200, FetchedAt = now });
        else
        {
            existing.Text = text;
            existing.HttpStatus = 200;
            existing.FetchedAt = now;
        }
        await db.SaveChangesAsync(ct);
    }

    private static SourcePageResult ToResult(SourcePage x) =>
        new(x.Url, x.HttpStatus == 200 && x.Text.Length > 0 ? x.Text : null, x.HttpStatus, x.HttpStatus == 200 ? null : $"Mã lỗi {x.HttpStatus}");

    private async Task<SourcePageResult> FetchOneAsync(string url, CancellationToken ct)
    {
        using var timeout = new CancellationTokenSource(PerPageTimeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        try
        {
            var client = httpClientFactory.CreateClient("SourceReader");
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            var status = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
                return new SourcePageResult(url, null, status, $"Máy chủ trả mã {status}");

            var contentType = response.Content.Headers.ContentType?.MediaType ?? "";
            if (contentType != "text/html" && contentType != "text/plain")
                return new SourcePageResult(url, null, status, "Không phải trang chữ (có thể là PDF hay tệp khác), dán chữ bằng tay nhé");

            var raw = await ReadUpToAsync(response, MaxBytes, linked.Token);
            var text = contentType == "text/html" ? await ExtractTextAsync(raw) : raw;
            return text.Trim().Length > 0
                ? new SourcePageResult(url, text, status, null)
                : new SourcePageResult(url, null, status, "Trang không có chữ đọc được");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new SourcePageResult(url, null, 0, "Mở trang quá 15 giây");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không mở được trang nguồn {Url}", url);
            return new SourcePageResult(url, null, 0, "Không mở được trang này, có thể đang chặn máy đọc");
        }
    }

    private static async Task<string> ReadUpToAsync(HttpResponseMessage response, long maxBytes, CancellationToken ct)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[64 * 1024];
        int read;
        while (buffer.Length < maxBytes && (read = await stream.ReadAsync(chunk, ct)) > 0)
            buffer.Write(chunk, 0, (int)Math.Min(read, maxBytes - buffer.Length));
        var encoding = response.Content.Headers.ContentType?.CharSet is { Length: > 0 } charset
            ? TryGetEncoding(charset) : System.Text.Encoding.UTF8;
        return encoding.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    private static System.Text.Encoding TryGetEncoding(string charset)
    {
        try { return System.Text.Encoding.GetEncoding(charset); }
        catch (ArgumentException) { return System.Text.Encoding.UTF8; }
    }

    /// <summary>Lấy chữ bằng AngleSharp: bỏ menu, kịch bản và kiểu dáng, giữ tiêu đề và đoạn văn.</summary>
    private static async Task<string> ExtractTextAsync(string html)
    {
        var context = BrowsingContext.New(Configuration.Default);
        using var document = await context.OpenAsync(req => req.Content(html));
        foreach (var el in document.QuerySelectorAll("script, style, nav, header, footer, aside, noscript, form").ToList())
            el.Remove();

        var title = document.Title ?? "";
        var parts = document.QuerySelectorAll("h1, h2, h3, h4, h5, h6, p, li")
            .Select(x => x.TextContent.Trim()).Where(x => x.Length > 0);
        return string.Join("\n", new[] { title }.Concat(parts).Where(x => x.Length > 0));
    }
}
