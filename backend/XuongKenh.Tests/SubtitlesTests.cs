using XuongKenh.Api.Services.Render;

namespace XuongKenh.Tests;

public class SubtitlesTests
{
    [Fact]
    public void Khong_cat_giua_so()
    {
        var lines = Subtitles.Split("Quãng đường khoảng 13.560 km, hết 11 ngày và một giờ.");
        Assert.Contains(lines, x => x.Contains("13.560 km"));
    }

    [Fact]
    public void Tong_thoi_gian_phu_de_bang_dung_do_dai_giong()
    {
        var scene = new TimedScene("Một câu đọc đủ dài để chia vài dòng phụ đề khác nhau.", "", VoiceMs: 5000, Frames: Subtitles.FramesFor(5000, 250));
        var cues = Subtitles.Build([scene]);
        Assert.Equal(5000, cues[^1].EndMs - cues[0].StartMs);
    }

    [Fact]
    public void Dong_khong_qua_34_ky_tu_tru_khi_mot_tu_dai_hon()
    {
        var narration = "Đây là một câu khá dài để kiểm tra việc chia dòng phụ đề sao cho không có dòng nào vượt quá ba mươi tư ký tự theo quy định, trừ khi bản thân một từ đã dài hơn mức đó rồi.";
        var lines = Subtitles.Split(narration);
        Assert.All(lines, line => Assert.True(line.Length <= 34 || !line.Contains(' '), $"Dòng quá dài: \"{line}\" ({line.Length} ký tự)"));
    }
}
