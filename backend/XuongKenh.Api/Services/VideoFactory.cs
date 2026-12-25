using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services;

/// <summary>Dựng video mới từ kịch bản viết sẵn, từ ý tưởng hoặc để trống.</summary>
public class VideoFactory(TimeProvider clock)
{
    public Video Blank(Guid channelId)
    {
        var video = New(channelId);
        video.Title = "Video mới";
        video.Stage = VideoStage.Idea;
        video.Scenes = [new Scene { Id = Guid.CreateVersion7() }];
        return video;
    }

    public Video FromScript(ScriptTemplate script, Guid channelId, DateOnly? date = null)
    {
        var video = FromIdeaCore(script.Idea, channelId);
        video.Title = script.Title;
        video.PublishDate = date;
        video.PersonalPrompt = script.PersonalPrompt;
        video.Caption = script.Caption;
        video.Tags = script.Tags;
        video.Scenes = [.. script.Scenes.Select(x => x.Copy())];
        return video;
    }

    /// <summary>Chưa có kịch bản thì chia dữ kiện thành từng cảnh để làm dàn ý.</summary>
    public Video FromIdea(Idea idea, Guid channelId)
    {
        var video = FromIdeaCore(idea, channelId);
        video.Title = idea.Animal.Length > 0 ? idea.Animal : idea.Hook;
        video.Tags = "#dongvat #thegioidongvat";

        var names = idea.Sources.Select(x => x.Name.Split(',')[0].Trim()).Where(x => x.Length > 0).Distinct().Take(3).ToArray();
        video.Caption = names.Length > 0 ? $"{idea.Hook} Nguồn: {string.Join(", ", names)}." : idea.Hook;

        string Keyword(int n) => idea.Keywords.Count == 0 ? "" : idea.Keywords[n % idea.Keywords.Count];
        video.Scenes =
        [
            new Scene { Id = Guid.CreateVersion7(), Narration = idea.Hook, Footage = idea.Angle, Keyword = Keyword(0) },
            .. Text.Sentences(idea.Fact).Select((x, n) => new Scene { Id = Guid.CreateVersion7(), Narration = x, Keyword = Keyword(n + 1) }),
            new Scene { Id = Guid.CreateVersion7(), Footage = "Câu kết hoặc câu hỏi của riêng bạn" },
        ];
        return video;
    }

    private Video FromIdeaCore(Idea idea, Guid channelId)
    {
        var video = New(channelId);
        video.IdeaId = idea.Id;
        video.Group = idea.Group;
        video.Format = idea.Format;
        video.Stage = VideoStage.Writing;
        video.Facts = idea.Fact;
        video.Caution = idea.Caution;
        video.Sources = [.. idea.Sources.Select(x => new SourceRef { Name = x.Name, Url = x.Url })];
        video.SourcesUnchecked = !idea.IsChecked;
        video.SpeciesId = idea.SpeciesId;
        return video;
    }

    private Video New(Guid channelId)
    {
        var now = clock.GetUtcNow();
        return new Video { Id = Guid.CreateVersion7(now), ChannelId = channelId, CreatedAt = now, UpdatedAt = now };
    }

    /// <summary>Gắn video vào loạt (prompt 21 mục 2): số tập đã lấy sẵn từ `Series.NextEpisode`, câu mở
    /// vào đầu lời cảnh 1, câu kết vào cuối lời cảnh cuối. Kiểu nội dung lấy theo loạt để thống nhất.</summary>
    public static void ApplySeries(Video video, Series series, int episodeNo)
    {
        video.SeriesId = series.Id;
        video.EpisodeNo = episodeNo;
        video.Format = series.Format;
        if (video.Scenes.Count == 0) return;
        if (series.Opening.Length > 0)
            video.Scenes[0].Narration = $"{series.Opening} {video.Scenes[0].Narration}".Trim();
        if (series.Closing.Length > 0)
            video.Scenes[^1].Narration = $"{video.Scenes[^1].Narration} {series.Closing}".Trim();
    }
}
