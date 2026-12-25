using System.ComponentModel.DataAnnotations;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Render;
using XuongKenh.Api.Services.Reports;

namespace XuongKenh.Api.Endpoints;

public record IdeaDto(string Id, string Group, string Format, string Animal, string EnglishName, string ScientificName,
    string Hook, string Fact, string Caution, string Angle, List<string> Keywords, List<SourceRef> Sources,
    IdeaOrigin Origin, bool IsChecked, bool IsBreaking, Guid? SpeciesId, DateTimeOffset CreatedAt)
{
    public static IdeaDto From(Idea x) => new(x.Id, x.Group, x.Format, x.Animal, x.EnglishName, x.ScientificName, x.Hook, x.Fact,
        x.Caution, x.Angle, x.Keywords, x.Sources, x.Origin, x.IsChecked, x.IsBreaking, x.SpeciesId, x.CreatedAt);
}

public record CreateIdeaRequest(
    [Required, StringLength(160)] string Hook,
    [Required, StringLength(80)] string Animal,
    [StringLength(2000)] string? Fact,
    [Required, AllowedValues("viet-nam", "bien", "thu", "chim", "con-trung", "bo-sat-luong-cu")] string Group,
    [MaxLength(10)] List<string>? SourceUrls);

public record ScriptDto(string IdeaId, string Group, string Title, string FootageNote, List<Scene> Scenes)
{
    public static ScriptDto From(ScriptTemplate x) => new(x.IdeaId, x.Idea.Group, x.Title, x.FootageNote, x.Scenes);
}

/// <summary>Số liệu (Views..NewFollowers) chỉ để đọc từ prompt 19 — ghi qua POST /api/videos/{id}/metrics,
/// PUT /api/videos/{id} chỉ còn dùng Platform/Url/PublishedAt (docs/04 mục 4).</summary>
public record PostDto(
    Platform Platform,
    [StringLength(500)] string? Url,
    [Range(0, long.MaxValue)] long? Views,
    [Range(0, 100)] double? Retention,
    [Range(0, long.MaxValue)] long? Likes,
    [Range(0, long.MaxValue)] long? NewFollowers,
    DateTimeOffset? PublishedAt);

public record VideoDto(Guid Id, uint Version, Guid ChannelId, string? IdeaId, string Title, string Group, string Format, VideoStage Stage,
    DateOnly? PublishDate, List<Scene> Scenes, string Caption, string Tags, string Facts, string Caution, string PersonalPrompt,
    List<SourceRef> Sources, bool SourcesUnchecked, bool AiDraft, List<FootageCredit> Credits, List<FootageCredit> ClipCredits,
    List<string> DoneChecks, List<PostDto> Posts, Guid? SpeciesId, string HookType, Guid? SeriesId, int? EpisodeNo,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)
{
    /// <param name="clipCredits">Tính từ tác giả và giấy phép của clip đang dùng, đọc bằng ClipCreditsLoader.</param>
    public static VideoDto From(Video x, List<FootageCredit> clipCredits) => new(x.Id, x.Version, x.ChannelId, x.IdeaId, x.Title, x.Group, x.Format, x.Stage, x.PublishDate,
        x.Scenes, x.Caption, x.Tags, x.Facts, x.Caution, x.PersonalPrompt, x.Sources, x.SourcesUnchecked, x.AiDraft, x.Credits, clipCredits,
        x.DoneChecks,
        [.. x.Posts.OrderBy(p => p.Platform).Select(p => new PostDto(p.Platform, p.Url, p.Views, p.Retention, p.Likes, p.NewFollowers, p.PublishedAt))],
        x.SpeciesId, x.HookType, x.SeriesId, x.EpisodeNo, x.CreatedAt, x.UpdatedAt);
}

/// <param name="IdeaId">Bỏ trống để tạo video trống. Ý có kịch bản viết sẵn thì dùng luôn kịch bản đó.</param>
/// <param name="SeriesId">Có giá trị thì video này là một tập mới trong loạt, số tập tự lấy từ `Series.NextEpisode`.</param>
public record CreateVideoRequest(Guid ChannelId, [StringLength(60)] string? IdeaId, Guid? SeriesId = null);

/// <summary>Sửa toàn bộ phần người dùng nhập được của một video.</summary>
public record UpdateVideoRequest(
    uint Version,
    [Required(AllowEmptyStrings = true), StringLength(200)] string Title,
    VideoStage Stage,
    DateOnly? PublishDate,
    [Required, MaxLength(60)] List<Scene> Scenes,
    [Required(AllowEmptyStrings = true), StringLength(5000)] string Caption,
    [Required(AllowEmptyStrings = true), StringLength(500)] string Tags,
    [Required(AllowEmptyStrings = true), StringLength(20000)] string Facts,
    [Required, MaxLength(20)] List<SourceRef> Sources,
    bool AiDraft,
    [Required, MaxLength(100)] List<FootageCredit> Credits,
    [Required, MaxLength(20)] List<string> DoneChecks,
    [Required, MaxLength(2)] List<PostDto> Posts,
    Guid? SpeciesId,
    [Required(AllowEmptyStrings = true), AllowedValues("", "cau-hoi", "su-that-nguoc", "con-so", "canh-la", "loi-ke")] string HookType,
    Guid? SeriesId,
    int? EpisodeNo);

/// <param name="From">Ngày bắt đầu theo giờ máy của người dùng.</param>
public record ScheduleRequest(Guid ChannelId, DateOnly From, bool IncludeScripts);

public record ScheduleResult(List<Guid> Created, List<Guid> Scheduled);

public record ChannelDto(
    Guid Id,
    [Required(AllowEmptyStrings = true), StringLength(60)] string Name,
    [Required(AllowEmptyStrings = true), StringLength(1000)] string Angle,
    [Required, MaxLength(7)] List<int> PostDays,
    TimeOnly PostTime,
    [Range(1.5, 7)] double Pace,
    [StringLength(80)] string TtsVoice,
    [Range(0.5, 2)] double TtsRate)
{
    public static ChannelDto From(Channel x) => new(x.Id, x.Name, x.Angle, x.PostDays, x.PostTime, x.Pace, x.TtsVoice, x.TtsRate);
}

/// <param name="Kind">Loại người dùng khai, dùng để so với ruột tệp thật đọc bằng ffprobe.</param>
public record MediaForm(
    MediaKind Kind,
    [StringLength(200)] string? Title,
    [StringLength(200)] string? Author,
    [StringLength(500)] string? AuthorUrl,
    [StringLength(60)] string? License,
    [StringLength(500)] string? LicenseUrl,
    [StringLength(500)] string? SourceUrl);

public record MediaPatchRequest(
    [StringLength(200)] string? Title,
    [StringLength(200)] string? Author,
    [StringLength(500)] string? AuthorUrl,
    [StringLength(60)] string? License,
    [StringLength(500)] string? LicenseUrl);

public record MediaDto(Guid Id, MediaKind Kind, MediaOrigin Origin, MediaStatus Status, string Title, long Bytes, int? Width, int? Height,
    int? DurationMs, string Author, string AuthorUrl, string License, string LicenseUrl, string SourceUrl, string Error, DateTimeOffset CreatedAt)
{
    public static MediaDto From(MediaAsset x) => new(x.Id, x.Kind, x.Origin, x.Status, x.Title, x.Bytes, x.Width, x.Height,
        x.DurationMs, x.Author, x.AuthorUrl, x.License, x.LicenseUrl, x.SourceUrl, x.Error, x.CreatedAt);
}

public record ClipDto(
    Guid AssetId,
    [Range(0, int.MaxValue)] int InMs,
    [Range(1, int.MaxValue)] int? DurationMs,
    ClipFit Fit,
    [Range(0, 1)] double FocusX,
    bool SpeciesOk);

public record EditSettingsDto(
    [Range(0, 3000)] int PauseMs,
    bool ShowSubtitles,
    bool ShowOnScreenText,
    Guid? MusicAssetId,
    [Range(-40, 0)] double MusicDb)
{
    public static EditSettingsDto From(EditSettings x) => new(x.PauseMs, x.ShowSubtitles, x.ShowOnScreenText, x.MusicAssetId, x.MusicDb);
}

public record EditSceneDto(Guid SceneId, int VoiceMs, int Frames, List<ClipDto> Clips, List<string> Problems);

public record EditDto(EditSettingsDto Settings, List<EditSceneDto> Scenes, int TotalMs, bool CanRender);

public record VoiceTakeDto(Guid Id, Guid AssetId, MediaOrigin Origin, MediaStatus Status, int? DurationMs, bool IsSelected, bool IsStale, DateTimeOffset CreatedAt);

/// <param name="IsStale">Lời đọc đã đổi sau khi thu.</param>
public record SceneVoiceDto(Guid SceneId, List<VoiceTakeDto> Takes);

public record JobDto(Guid Id, string Type, JobStatus Status, Guid? VideoId, int Progress, string Message, string Error,
    DateTimeOffset CreatedAt, DateTimeOffset? FinishedAt)
{
    public static JobDto From(Job x) => new(x.Id, x.Type, x.Status, x.VideoId, x.Progress, x.Message, x.Error, x.CreatedAt, x.FinishedAt);
}

public record RenderDto(Guid Id, RenderProfile Profile, Guid? JobId, Guid? AssetId, bool IsOutdated, DateTimeOffset CreatedAt)
{
    public static RenderDto From(Render x, bool isOutdated) => new(x.Id, x.Profile, x.JobId, x.AssetId, isOutdated, x.CreatedAt);
}

public record RenderIssue(Guid SceneId, List<string> Problems);

public record CreateRenderRequest(RenderProfile Profile);

public record FootageProviderStatus(string Provider, bool Enabled);

public record FootageResult(string Provider, string ExternalId, string Title, string Author, string AuthorUrl, string License, string LicenseUrl,
    string SourceUrl, string PreviewUrl, string ThumbUrl, int Width, int Height, int? DurationMs, bool IsImage, bool AlreadyInLibrary)
{
    public static FootageResult From(string provider, Services.Footage.FootageItem x, bool alreadyInLibrary) => new(
        provider, x.ExternalId, x.Title, x.Author, x.AuthorUrl, x.License, x.LicenseUrl, x.SourceUrl, x.PreviewUrl, x.ThumbUrl,
        x.Width, x.Height, x.DurationMs, x.IsImage, alreadyInLibrary);
}

public record ImportFootageRequest([Required] string Provider, [Required] string ExternalId);

public record TtsUsageDto(long Characters, long FreeTierLimit);

/// <param name="Text">Chỉ đọc 200 ký tự đầu, phần sau bị cắt lặng lẽ (endpoint tự cắt, không trả lỗi).</param>
public record TtsPreviewRequest([Required, StringLength(2000)] string Text, [Required] string Voice, [Range(0.5, 2)] double Rate);

/// <param name="SceneIds">Để trống thì chỉ đọc cảnh chưa có giọng. Chỉ rõ cảnh mới đọc đè, nhưng không bao giờ thay giọng người thật.</param>
public record TtsEnqueueRequest(List<Guid>? SceneIds, string? Voice, double? Rate);

public record UserDto(Guid Id, string Username, string DisplayName, UserRole Role, bool IsDisabled)
{
    public static UserDto From(User x) => new(x.Id, x.Username, x.DisplayName, x.Role, x.DisabledAt is not null);
}

public record AuthStateDto(bool NeedsSetup, UserDto? User);

public record SetupRequest(
    [Required] string Code,
    [Required, StringLength(40, MinimumLength = 2)] string Username,
    [Required, StringLength(80, MinimumLength = 1)] string DisplayName,
    [Required, StringLength(200, MinimumLength = 10)] string Password);

public record LoginRequest([Required] string Username, [Required] string Password);

public record ChangePasswordRequest([Required] string CurrentPassword, [Required, StringLength(200, MinimumLength = 10)] string NewPassword);

public record CreateUserRequest(
    [Required, StringLength(40, MinimumLength = 2)] string Username,
    [Required, StringLength(80, MinimumLength = 1)] string DisplayName,
    [Required, StringLength(200, MinimumLength = 10)] string Password,
    UserRole Role);

/// <param name="NewPassword">Có giá trị thì đổi mật khẩu luôn, phiên cũ của người đó hết hiệu lực.</param>
public record UpdateUserRequest(string? DisplayName, bool? IsDisabled, string? NewPassword);

public record StatRow(string Key, double AverageViews, int Videos);

public record BestVideo(Guid Id, string Title, long Views);

public record StatsDto(int VideosWithViews, BestVideo? Best, List<StatRow> ByGroup, List<StatRow> ByFormat, List<StatRow> ByPlatform);

/// <summary>Không bao giờ có khóa, kể cả đã mã hóa.</summary>
public record AccountDto(Guid Id, Guid ChannelId, Platform Platform, string ExternalId, string DisplayName, AccountStatus Status)
{
    public static AccountDto From(ConnectedAccount x) => new(x.Id, x.ChannelId, x.Platform, x.ExternalId, x.DisplayName, x.Status);
}

public record PublishRequest(Platform Platform, PublishMode Mode, Guid RenderId,
    [Required, StringLength(100, MinimumLength = 1)] string Title,
    string Description, List<string> Tags, DateTimeOffset? PublishAt, bool MadeForKids, bool SyntheticMedia, bool PaidPromotion);

public record PublicationDto(Guid Id, Platform Platform, PublishMode Mode, PublicationStatus Status, string Title,
    DateTimeOffset? PublishAt, string ExternalUrl, string Error, Guid? JobId, DateTimeOffset UpdatedAt);

public record LookalikeDto([Required, StringLength(120)] string Name, [Required(AllowEmptyStrings = true), StringLength(500)] string HowToTell);

public record SpeciesDto(Guid Id, string ViName, string EnglishName, string ScientificName, string AcceptedName, string MatchType,
    List<LookalikeDto> Lookalikes, DateTimeOffset? CheckedAt)
{
    public static SpeciesDto From(Species x) => new(x.Id, x.ViName, x.EnglishName, x.ScientificName, x.AcceptedName, x.MatchType,
        [.. x.Lookalikes.Select(l => new LookalikeDto(l.Name, l.HowToTell))], x.CheckedAt);
}

public record SpeciesRequest(
    [Required, StringLength(120, MinimumLength = 1)] string ViName,
    [Required(AllowEmptyStrings = true), StringLength(120)] string EnglishName,
    [Required, StringLength(120, MinimumLength = 1)] string ScientificName,
    [Required, MaxLength(20)] List<LookalikeDto> Lookalikes);

/// <param name="IsStale">Lời đọc của cảnh đã đổi sau lần kiểm chứng này.</param>
public record ClaimDto(Guid Id, Guid SceneId, string Text, string SourceUrl, string Quote, bool? QuoteFound, Verdict Verdict,
    string Note, bool IsAccepted, bool IsStale)
{
    public static ClaimDto From(NarrationClaim x, bool isStale) =>
        new(x.Id, x.SceneId, x.Text, x.SourceUrl, x.Quote, x.QuoteFound, x.Verdict, x.Note, x.AcceptedAt is not null, isStale);
}

public record SourcePageRequest([Required, StringLength(500)] string Url, [Required(AllowEmptyStrings = true), StringLength(500000)] string Text);

public record MetricPointDto(DateTimeOffset CapturedAt, int? AgeHours, long? Views, long? EngagedViews, long? Likes, long? Comments,
    long? Shares, double? AverageViewPercentage, double? AverageViewSeconds, long? NewFollowers, bool IsManual)
{
    public static MetricPointDto From(MetricSnapshot x) => new(x.CapturedAt, x.AgeHours, x.Views, x.EngagedViews, x.Likes,
        x.Comments, x.Shares, x.AverageViewPercentage, x.AverageViewSeconds, x.NewFollowers, x.IsManual);
}

/// <summary>Đoạn của một cảnh trên đường giữ chân, tính từ bản dựng đã đăng (không đổi dù kịch bản sửa sau đó).</summary>
public record SceneBoundaryDto(Guid SceneId, double Start, double End);

public record PlatformMetricsDto(Platform Platform, DateTimeOffset? PublishedAt, List<MetricPointDto> Points,
    List<RetentionPoint> Retention, List<SceneBoundaryDto> SceneBoundaries);

/// <summary>Nhập tay cho TikTok (prompt 19 mục 5): mỗi lần lưu là một mốc mới.</summary>
public record ManualMetricRequest(
    Platform Platform,
    [Range(0, long.MaxValue)] long? Views,
    [Range(0, 100)] double? Retention,
    [Range(0, long.MaxValue)] long? Likes,
    [Range(0, long.MaxValue)] long? NewFollowers);

public record WeeklyReportDto(Guid Id, DateOnly WeekStart, WeeklyNumbers Numbers, List<string> Lessons, DateTimeOffset CreatedAt)
{
    private const int MaxLessons = 3;

    public static WeeklyReportDto From(WeeklyReport x) => new(x.Id, x.WeekStart, WeeklyNumbers.Parse(x.Numbers),
        x.Lessons.Length == 0 ? [] : [.. x.Lessons.Split('\n', StringSplitOptions.RemoveEmptyEntries).Take(MaxLessons)],
        x.CreatedAt);
}

public record SaveLessonsRequest([Required, MaxLength(3)] List<string> Lessons);

public record SeriesDto(Guid Id, Guid ChannelId, string Name, string Description, string Format, string Opening, string Closing, int NextEpisode)
{
    public static SeriesDto From(Series x) => new(x.Id, x.ChannelId, x.Name, x.Description, x.Format, x.Opening, x.Closing, x.NextEpisode);
}

public record SeriesRequest(
    Guid ChannelId,
    [Required, StringLength(80, MinimumLength = 1)] string Name,
    [Required(AllowEmptyStrings = true), StringLength(2000)] string Description,
    [Required, AllowedValues("su-that", "hieu-lam", "hanh-vi", "so-sanh", "bao-ton")] string Format,
    [Required(AllowEmptyStrings = true), StringLength(300)] string Opening,
    [Required(AllowEmptyStrings = true), StringLength(300)] string Closing);

public record CreateChannelRequest([Required(AllowEmptyStrings = true), StringLength(60)] string Name);
