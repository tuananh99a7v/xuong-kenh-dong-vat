using XuongKenh.Api.Services.Metrics;

namespace XuongKenh.Tests;

public class YouTubeLinkParserTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?list=PL123&v=dQw4w9WgXcQ&index=2", "dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/v/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    public void Doc_dung_ma_tu_5_dang_lien_youtube(string url, string expected)
    {
        Assert.Equal(expected, YouTubeLinkParser.ExtractVideoId(url));
    }

    [Theory]
    [InlineData("https://www.tiktok.com/@kenh/video/123456")]
    [InlineData("không phải link gì cả")]
    [InlineData("")]
    public void Link_la_bo_qua(string url)
    {
        Assert.Null(YouTubeLinkParser.ExtractVideoId(url));
    }
}
