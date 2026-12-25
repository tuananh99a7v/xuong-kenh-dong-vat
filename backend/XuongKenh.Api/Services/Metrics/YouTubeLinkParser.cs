using System.Text.RegularExpressions;

namespace XuongKenh.Api.Services.Metrics;

/// <summary>Lấy mã video từ link YouTube dán tay (prompt 19 mục 4), cho video cũ chưa đăng qua app theo dõi
/// được số liệu luôn. Null là link không phải YouTube hay không đọc được mã.</summary>
public static partial class YouTubeLinkParser
{
    public static string? ExtractVideoId(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var match = Pattern().Match(url);
        return match.Success ? match.Groups["id"].Value : null;
    }

    // 5 dạng: watch?v=, youtu.be/, shorts/, embed/, v/ (dạng cũ nhưng vẫn còn dùng được).
    [GeneratedRegex(
        """(?:youtube\.com/(?:watch\?(?:[^#\s]*&)?v=|shorts/|embed/|v/)|youtu\.be/)(?<id>[A-Za-z0-9_-]{6,})""",
        RegexOptions.IgnoreCase)]
    private static partial Regex Pattern();
}
