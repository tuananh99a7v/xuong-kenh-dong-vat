using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Api.Services.Ai;

/// <summary>Máy chủ tự kiểm tra lại từng dòng Claude trả về, không tin nguyên văn (docs/18 mục 6).</summary>
public static class ClaimVerification
{
    public static List<NarrationClaim> Verify(Video video, List<ClaimAnswer> answers, IReadOnlyDictionary<string, SourcePageResult> pages, DateTimeOffset now)
    {
        var sceneIds = video.Scenes.Select(x => x.Id).ToHashSet();
        var sourceUrls = video.Sources.Select(x => x.Url).ToHashSet();
        var hashByScene = video.Scenes.ToDictionary(x => x.Id, x => Text.NarrationHash(x.Narration));

        List<NarrationClaim> result = [];
        foreach (var a in answers)
        {
            // Mã cảnh phải thuộc video, địa chỉ phải nằm trong sources — bỏ qua dòng nào không đúng,
            // không tự ý sửa thành giá trị khác (có thể là Claude bịa).
            if (!sceneIds.Contains(a.SceneId)) continue;
            if (a.SourceUrl.Length > 0 && !sourceUrls.Contains(a.SourceUrl)) continue;

            var page = a.SourceUrl.Length > 0 ? pages.GetValueOrDefault(a.SourceUrl) : null;
            bool? quoteFound = null;
            var verdict = a.Verdict;
            if (a.SourceUrl.Length > 0 && page?.Text is { Length: > 0 } text)
            {
                quoteFound = a.Quote.Length > 0 && Quotes.IsIn(text, a.Quote);
                // Chỉ hạ Supported xuống Missing khi không thấy câu trích thật — các verdict khác (Partial,
                // Wrong) là nhận định của Claude về nội dung, không phải thứ dò chữ máy móc xác nhận được.
                if (verdict == Verdict.Supported && !quoteFound.Value) verdict = Verdict.Missing;
            }

            result.Add(new NarrationClaim
            {
                Id = Guid.CreateVersion7(now),
                VideoId = video.Id,
                SceneId = a.SceneId,
                Text = a.Text,
                SourceUrl = a.SourceUrl,
                Quote = a.Quote,
                QuoteFound = quoteFound,
                Verdict = verdict,
                Note = a.Note,
                NarrationHash = hashByScene.GetValueOrDefault(a.SceneId, ""),
                CreatedAt = now,
            });
        }
        return result;
    }
}
