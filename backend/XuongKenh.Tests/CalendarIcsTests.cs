using System.Text;
using XuongKenh.Api.Services;

namespace XuongKenh.Tests;

public class CalendarIcsTests
{
    [Fact]
    public void Gio_bat_dau_dung_mui_gio_viet_nam_quy_ve_utc()
    {
        // 19:00 giờ Việt Nam (UTC+7) ngày 30/12/2026 là 12:00 UTC.
        var ics = CalendarIcs.BuildVideoReminder(Guid.NewGuid(), "Video", new DateOnly(2026, 12, 30), new TimeOnly(19, 0), "https://x/video",
            new DateTimeOffset(2026, 12, 20, 0, 0, 0, TimeSpan.Zero));

        Assert.Contains("DTSTART:20261230T120000Z", ics);
    }

    [Fact]
    public void Dau_phay_va_chu_tieng_viet_duoc_ma_hoa_dung()
    {
        var ics = CalendarIcs.BuildVideoReminder(Guid.NewGuid(), "Bạch tuộc, mực và cá mập", new DateOnly(2026, 12, 30), new TimeOnly(19, 0),
            "https://x/video", DateTimeOffset.UtcNow);

        Assert.Contains("Bạch tuộc\\, mực và cá mập", Unfold(ics));
        // Chuỗi gốc không còn dấu phẩy nào chưa thoát trong dòng SUMMARY.
        var summaryLine = Unfold(ics).Split("\r\n").First(l => l.StartsWith("SUMMARY:"));
        Assert.DoesNotContain(",", summaryLine.Replace("\\,", ""));
    }

    [Fact]
    public void Dong_dai_gap_dung_75_octet_khong_cat_giua_ky_tu_nhieu_byte()
    {
        var longTitle = string.Concat(Enumerable.Repeat("Động vật kỳ lạ dưới đáy đại dương sâu thẳm ", 5));
        var ics = CalendarIcs.BuildVideoReminder(Guid.NewGuid(), longTitle, new DateOnly(2026, 12, 30), new TimeOnly(19, 0),
            "https://x/video", DateTimeOffset.UtcNow);

        var lines = ics.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            Assert.True(Encoding.UTF8.GetByteCount(line) <= 75, $"Dòng vượt quá 75 octet: {line}");
            // Mỗi dòng phải tự ghép lại được thành chuỗi UTF-8 hợp lệ, không bị cắt giữa ký tự.
            Assert.DoesNotContain('�', Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(line)));
        }

        // Nối các dòng tiếp nối (bỏ khoảng trắng đầu dòng) phải ra đúng nội dung gốc không mất chữ.
        Assert.Contains(longTitle, Unfold(ics));
    }

    private static string Unfold(string ics) => ics.Replace("\r\n ", "");
}
