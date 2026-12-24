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

    [Fact]
    public void Chu_tren_man_hinh_go_lenh_ass_gia_khong_vo_dinh_dang()
    {
        // {\fs200} và \N là lệnh thật của ASS (đổi cỡ chữ, xuống dòng); người dùng gõ vào không được làm vỡ định dạng.
        var scene = new TimedScene("Câu có lệnh giả {\\fs200}\\Nở giữa", "Chữ màn hình {\\fs200}\\N", VoiceMs: 1000, Frames: Subtitles.FramesFor(1000, 250));
        var ass = Subtitles.ToAss([scene], Subtitles.Build([scene]));

        Assert.DoesNotContain("{\\fs200}", ass);
        Assert.DoesNotContain("\\N", ass);
        Assert.Contains("[Events]", ass);
        Assert.True(ass.Split("Dialogue:").Length - 1 >= 2); // Ít nhất một dòng chữ màn hình, một dòng phụ đề.
    }
}
