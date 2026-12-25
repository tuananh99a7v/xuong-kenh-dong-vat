using System.Text;
using XuongKenh.Api.Jobs;

namespace XuongKenh.Api.Services;

/// <summary>Dựng một tệp .ics (RFC 5545) nhắc đăng video, đúng giờ Việt Nam. Thuần, không đụng database,
/// để test được không cần FFmpeg hay Docker.</summary>
public static class CalendarIcs
{
    public static string BuildVideoReminder(Guid videoId, string title, DateOnly publishDate, TimeOnly postTime, string videoUrl, DateTimeOffset now)
    {
        var local = DateTime.SpecifyKind(publishDate.ToDateTime(postTime), DateTimeKind.Unspecified);
        var startUtc = TimeZoneInfo.ConvertTimeToUtc(local, RecurringScheduler.Zone);

        var sb = new StringBuilder();
        AppendLine(sb, "BEGIN:VCALENDAR");
        AppendLine(sb, "VERSION:2.0");
        AppendLine(sb, "PRODID:-//Xuong Kenh Dong Vat//vi");
        AppendLine(sb, "CALSCALE:GREGORIAN");
        AppendLine(sb, "BEGIN:VEVENT");
        AppendLine(sb, $"UID:{videoId}@xuong-kenh-dong-vat");
        AppendLine(sb, $"DTSTAMP:{Stamp(now.UtcDateTime)}");
        AppendLine(sb, $"DTSTART:{Stamp(startUtc)}");
        AppendLine(sb, $"SUMMARY:{Escape($"Đăng video: {title}")}");
        AppendLine(sb, $"DESCRIPTION:{Escape($"Nhắc đăng video. Mở trang Đăng: {videoUrl}")}");
        AppendLine(sb, $"URL:{Escape(videoUrl)}");
        AppendLine(sb, "BEGIN:VALARM");
        AppendLine(sb, "ACTION:DISPLAY");
        AppendLine(sb, $"DESCRIPTION:{Escape($"Sắp tới giờ đăng: {title}")}");
        AppendLine(sb, "TRIGGER:-PT15M");
        AppendLine(sb, "END:VALARM");
        AppendLine(sb, "END:VEVENT");
        AppendLine(sb, "END:VCALENDAR");
        return sb.ToString();
    }

    private static string Stamp(DateTime utc) => utc.ToString("yyyyMMdd'T'HHmmss'Z'");

    /// <summary>Thoát dấu phẩy, chấm phẩy, gạch chéo ngược và xuống dòng theo đúng RFC 5545 3.3.11.</summary>
    private static string Escape(string text) => text
        .Replace("\\", "\\\\")
        .Replace(",", "\\,")
        .Replace(";", "\\;")
        .Replace("\r\n", "\\n")
        .Replace("\n", "\\n");

    /// <summary>Gập dòng dài đúng 75 octet UTF-8 mỗi dòng (dòng tiếp theo chừa 1 octet cho khoảng trắng đầu
    /// dòng), không cắt giữa một ký tự nhiều byte.</summary>
    private static void AppendLine(StringBuilder sb, string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        var offset = 0;
        var first = true;
        do
        {
            var limit = first ? 75 : 74;
            var take = Math.Min(limit, bytes.Length - offset);
            while (take > 0 && offset + take < bytes.Length && (bytes[offset + take] & 0xC0) == 0x80) take--;
            if (!first) sb.Append(' ');
            sb.Append(Encoding.UTF8.GetString(bytes, offset, take));
            sb.Append("\r\n");
            offset += take;
            first = false;
        } while (offset < bytes.Length);
    }
}
