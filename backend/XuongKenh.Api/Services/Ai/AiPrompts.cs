using System.Text;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Ai;

/// <summary>Câu lệnh gửi cho Claude. Dùng chung cho cả gọi API lẫn khi bạn tự dán vào ứng dụng Claude.</summary>
/// <param name="Prompt">Nội dung câu lệnh.</param>
/// <param name="NeedsWeb">Có cần tìm trên web không.</param>
public record AiPrompt(string Prompt, bool NeedsWeb);

public static class AiPrompts
{
    private const int MinFactLength = 40;

    public static bool NeedsWeb(Video video) => video.Facts.Trim().Length < MinFactLength;

    public static AiPrompt Script(ChannelSettings channel, Video video)
    {
        var web = NeedsWeb(video);
        var text = new StringBuilder(Voice(channel)).AppendLine()
            .AppendLine($"Viết kịch bản video dọc 35 đến 50 giây (120 đến 170 tiếng) cho đề tài: \"{video.Title}\".")
            .AppendLine(web
                ? "Tìm trên web các trang đáng tin (bảo tàng, đại học, vườn thú, cơ quan bảo tồn, bài nghiên cứu) và chỉ dùng điều đọc được ở đó."
                : $"CHỈ dùng các dữ kiện sau, không thêm con số hay chi tiết nào khác:\n<du_kien>\n{Text.Clip(video.Facts, 4000)}\n</du_kien>");
        if (video.Caution.Length > 0) text.AppendLine($"Điều dễ nói sai, phải tránh:\n<tranh>\n{video.Caution}\n</tranh>");
        text.AppendLine("Yêu cầu: 6 đến 8 cảnh. Cảnh 1 là câu mở đầu dưới 15 tiếng, đúng sự thật, gây tò mò. Câu ngắn, giọng nói chuyện, không sáo rỗng, không biểu tượng cảm xúc, không dùng dấu gạch ngang dài. Cảnh cuối là câu hỏi hoặc lời mời thật tự nhiên. Đừng cổ vũ bắt, nuôi, cù hay ăn động vật hoang dã.")
            .Append("""Chỉ trả về JSON: {"scenes":[{"narration":"lời đọc","onScreenText":"chữ trên màn hình, dưới 7 từ","footage":"mô tả cảnh quay","keyword":"english stock footage keyword"}],"caption":"mô tả video 1-2 câu có tên nguồn","tags":"#dongvat và 2-3 thẻ khác" """.TrimEnd());
        if (web) text.Append(""","facts":"các dữ kiện đã dùng","sources":[{"name":"tên trang","url":"https://..."}]""");
        return new AiPrompt(text.Append('}').ToString(), web);
    }

    public static AiPrompt Hooks(ChannelSettings channel, Video video)
    {
        var facts = video.Facts.Trim().Length > 0 ? video.Facts : string.Join("\n", video.Scenes.Select(x => x.Narration));
        return new AiPrompt($"""
            {Voice(channel)}
            Viết 5 câu mở đầu khác nhau (dưới 15 tiếng mỗi câu) cho video "{video.Title}". Mỗi câu phải đúng với dữ kiện sau, không phóng đại, không dùng dấu gạch ngang dài:
            <du_kien>
            {Text.Clip(facts, 4000)}
            </du_kien>
            Chỉ trả về JSON là một mảng 5 chuỗi.
            """, false);
    }

    public static AiPrompt Ideas(ChannelSettings channel, string? topic, IEnumerable<string> known)
    {
        var about = string.IsNullOrWhiteSpace(topic) ? "" : $", chủ đề: \"{Text.Clip(topic, 200)}\"";
        return new AiPrompt($$"""
            {{Voice(channel)}}
            Tìm trên web 5 sự thật thú vị về động vật để làm video ngắn{{about}}. Chỉ dùng trang đáng tin (bảo tàng, đại học, vườn thú, cơ quan bảo tồn, nghiên cứu, tạp chí khoa học), không dùng Wikipedia hay blog. Tránh các con đã có: {{string.Join(", ", known)}}.
            Mỗi ý phải có ít nhất một link nguồn bạn thực sự tìm thấy; ý nào không có nguồn thì bỏ.
            Chỉ trả về JSON là một mảng: [{"hook":"câu mở đầu dưới 14 từ, đúng sự thật","animal":"tên tiếng Việt","group":"một trong: {{string.Join(", ", Catalog.Groups)}}","format":"một trong: {{string.Join(", ", Catalog.Formats)}}","fact":"2-4 câu","caution":"điều dễ nói sai","keywords":["english footage keyword"],"sources":[{"name":"tên trang","url":"https://..."}]}]
            """, true);
    }

    public static AiPrompt Names(ChannelSettings channel) => new($$"""
        {{Voice(channel)}}
        Gợi ý 8 tên kênh tiếng Việt ngắn (2 đến 4 từ), dễ nhớ, dễ đọc, không trùng tên thương hiệu nổi tiếng, mỗi tên kèm một dòng giới thiệu kênh dưới 80 ký tự. Chỉ trả về JSON là một mảng [{"name":"","intro":""}].
        """, false);

    private static string Voice(ChannelSettings channel) =>
        $"Kênh video ngắn tiếng Việt về thế giới động vật{(channel.Name.Length > 0 ? $" tên \"{channel.Name}\"" : "")}."
        + (channel.Angle.Length > 0 ? $" Góc nhìn của kênh: {channel.Angle}." : "");
}
