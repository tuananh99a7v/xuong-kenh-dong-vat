using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace XuongKenh.Api.Services;

public static partial class Text
{
    /// <summary>SHA-256 của lời đọc sau khi bỏ khoảng trắng thừa, dùng để biết bản thu có còn khớp lời hiện tại không.</summary>
    public static string NarrationHash(string narration)
    {
        var normalized = ExtraSpace().Replace(narration.Trim(), " ");
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex ExtraSpace();

    /// <summary>Chỉ nhận địa chỉ http hoặc https, trả về chuỗi rỗng nếu không hợp lệ.</summary>
    public static string HttpUrl(string? value) =>
        Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri.AbsoluteUri
            : "";

    public static string Clip(string? value, int max)
    {
        var text = value?.Trim() ?? "";
        return text.Length <= max ? text : text[..max].TrimEnd();
    }

    /// <summary>Tách câu, không cắt giữa số như 13.560 km.</summary>
    public static string[] Sentences(string? value) =>
        SentenceEnd().Split(value?.Trim() ?? "").Where(x => x.Length > 0).ToArray();

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex SentenceEnd();

    /// <summary>Giọng máy đọc "13.560" thành "mười ba chấm năm trăm sáu mươi"; bỏ dấu chấm hàng nghìn
    /// trước khi gửi đi để đọc đúng "mười ba nghìn năm trăm sáu mươi". Chỉ dùng cho câu gửi TTS,
    /// lời hiển thị và phụ đề vẫn giữ nguyên dấu chấm.</summary>
    public static string StripThousandsSeparators(string text) => ThousandsSeparator().Replace(text, "");

    [GeneratedRegex(@"(?<=\d)\.(?=\d{3}(\D|$))")]
    private static partial Regex ThousandsSeparator();
}
