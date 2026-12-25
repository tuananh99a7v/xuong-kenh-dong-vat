// Chép từ docs/ma-mau/BaoVe.cs ngày 24/12/2026, đã chạy thử trên .NET 10.0.16.
using System.Globalization;
using System.Text;

namespace XuongKenh.Api.Services.Security;

/// <summary>Câu trích có thật trong trang không. Bỏ qua khác biệt về khoảng trắng, dấu ngoặc, dấu câu và chữ hoa.</summary>
public static class Quotes
{
    private const int MinLength = 20;

    public static bool IsIn(string pageText, string quote)
    {
        // AI hay nối hai đoạn bằng dấu ba chấm, nên tìm từng đoạn theo đúng thứ tự.
        var parts = quote.Split(["...", "…", "[...]"], StringSplitOptions.RemoveEmptyEntries).Select(Normalize).Where(x => x.Length > 0).ToArray();
        if (parts.Sum(x => x.Length) < MinLength) return false;
        var page = Normalize(pageText);
        var from = 0;
        foreach (var part in parts)
        {
            var at = page.IndexOf(part, from, StringComparison.Ordinal);
            if (at < 0) return false;
            from = at + part.Length;
        }
        return true;
    }

    private static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormKC))
        {
            if (char.IsLetterOrDigit(c) || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) result.Append(char.ToLowerInvariant(c));
            else if (result.Length > 0 && result[^1] != ' ') result.Append(' ');
        }
        return result.ToString().Trim();
    }
}
