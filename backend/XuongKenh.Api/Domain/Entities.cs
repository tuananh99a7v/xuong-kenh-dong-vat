using XuongKenh.Api.Services.Render;

namespace XuongKenh.Api.Domain;

public class Idea
{
    public string Id { get; set; } = "";
    public string Group { get; set; } = Catalog.DefaultGroup;
    public string Format { get; set; } = Catalog.DefaultFormat;
    public string Animal { get; set; } = "";
    public string EnglishName { get; set; } = "";
    public string ScientificName { get; set; } = "";
    public string Hook { get; set; } = "";
    public string Fact { get; set; } = "";
    /// <summary>Chỗ dễ nói sai.</summary>
    public string Caution { get; set; } = "";
    /// <summary>Gợi ý cách quay.</summary>
    public string Angle { get; set; } = "";
    public List<string> Keywords { get; set; } = [];
    public List<SourceRef> Sources { get; set; } = [];
    public IdeaOrigin Origin { get; set; }
    /// <summary>Bạn đã mở nguồn đọc lại chưa. Ý do Claude tìm mặc định là chưa.</summary>
    public bool IsChecked { get; set; }
    /// <summary>Tin còn mới, cần kiểm tra lại trước khi đăng.</summary>
    public bool IsBreaking { get; set; }
    /// <summary>Gắn tự động theo tên khoa học trùng với một loài đã có (prompt 16).</summary>
    public Guid? SpeciesId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

/// <summary>Kịch bản viết sẵn cho một ý tưởng.</summary>
public class ScriptTemplate
{
    public string IdeaId { get; set; } = "";
    public Idea Idea { get; set; } = null!;
    public int SortOrder { get; set; }
    public string Title { get; set; } = "";
    public string FootageNote { get; set; } = "";
    /// <summary>Gợi ý câu riêng của người làm kênh.</summary>
    public string PersonalPrompt { get; set; } = "";
    public List<Scene> Scenes { get; set; } = [];
    public string Caption { get; set; } = "";
    public string Tags { get; set; } = "";
}

public class Video
{
    public Guid Id { get; set; }
    public Guid ChannelId { get; set; }
    public string? IdeaId { get; set; }
    public Idea? Idea { get; set; }
    public string Title { get; set; } = "";
    public string Group { get; set; } = Catalog.DefaultGroup;
    public string Format { get; set; } = Catalog.DefaultFormat;
    public VideoStage Stage { get; set; }
    public DateOnly? PublishDate { get; set; }
    public List<Scene> Scenes { get; set; } = [];
    public string Caption { get; set; } = "";
    public string Tags { get; set; } = "";
    public string Facts { get; set; } = "";
    public string Caution { get; set; } = "";
    public string PersonalPrompt { get; set; } = "";
    public List<SourceRef> Sources { get; set; } = [];
    /// <summary>Ý tưởng gốc do Claude tìm và chưa được kiểm tra nguồn.</summary>
    public bool SourcesUnchecked { get; set; }
    /// <summary>Kịch bản do Claude viết và chưa được đọc lại.</summary>
    public bool AiDraft { get; set; }
    public List<FootageCredit> Credits { get; set; } = [];
    /// <summary>Mã các mục đã tích trong danh sách kiểm tra trước khi đăng.</summary>
    public List<string> DoneChecks { get; set; } = [];
    public List<VideoPost> Posts { get; set; } = [];
    /// <summary>Loài video đang nói tới (prompt 16). Có giá trị thì mục kiểm tra "loai" tự tính theo clip
    /// đã xác nhận, không tích tay được nữa.</summary>
    public Guid? SpeciesId { get; set; }
    /// <summary>Kiểu câu mở đầu, chọn ở màn Kịch bản (prompt 19), để so kết quả theo kiểu ở prompt 20.</summary>
    public string HookType { get; set; } = "";
    /// <summary>Loạt video đang thuộc về (prompt 21), trống là video rời.</summary>
    public Guid? SeriesId { get; set; }
    /// <summary>Số tập trong loạt, lấy từ `Series.NextEpisode` lúc tạo, không dùng lại số của tập đã xóa.</summary>
    public int? EpisodeNo { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    /// <summary>Lấy từ cột hệ thống xmin của PostgreSQL, dùng để phát hiện sửa chồng nhau.</summary>
    public uint Version { get; set; }
}

/// <summary>Một lần đăng của video trên một nền tảng, kèm số liệu.</summary>
public class VideoPost
{
    public Guid VideoId { get; set; }
    public Platform Platform { get; set; }
    public string Url { get; set; } = "";
    public long? Views { get; set; }
    /// <summary>Phần trăm người ở lại xem, 0 đến 100.</summary>
    public double? Retention { get; set; }
    public long? Likes { get; set; }
    public long? NewFollowers { get; set; }
    /// <summary>Mã video trên nền tảng (prompt 14), để biết video trên YouTube/TikTok nào ứng với dòng này.</summary>
    public string? ExternalId { get; set; }
    /// <summary>YouTube lấy từ snippet.publishedAt; TikTok đặt bằng lúc lần đầu lưu link, sửa tay được
    /// (prompt 19). Thiếu giờ này thì video không vào được bản so 7 ngày ở prompt 20.</summary>
    public DateTimeOffset? PublishedAt { get; set; }

    public bool IsEmpty => Url == "" && ExternalId is null && Views is null && Retention is null && Likes is null
        && NewFollowers is null && PublishedAt is null;
}

/// <summary>Một việc chạy ở tiến trình worker, xem tiến độ và hủy được từ giao diện.</summary>
public class Job
{
    public Guid Id { get; set; }
    public string Type { get; set; } = "";
    public JobStatus Status { get; set; }
    /// <summary>JSON riêng cho từng loại việc.</summary>
    public string Payload { get; set; } = "{}";
    public string? Result { get; set; }
    public Guid? VideoId { get; set; }
    /// <summary>Có giá trị thì bấm hai lần không tạo hai việc giống nhau.</summary>
    public string? DedupeKey { get; set; }
    public int Priority { get; set; }
    public int Attempts { get; set; }
    public int MaxAttempts { get; set; } = 3;
    public DateTimeOffset RunAt { get; set; }
    public int Progress { get; set; }
    public string Message { get; set; } = "";
    /// <summary>Câu cho người dùng đọc. Chi tiết kỹ thuật nằm trong log.</summary>
    public string Error { get; set; } = "";
    public bool CancelRequested { get; set; }
    public string? LockedBy { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
}

/// <summary>Việc chạy mỗi ngày theo giờ Việt Nam: dọn dẹp, kéo số liệu...</summary>
public class RecurringJob
{
    public string Type { get; set; } = "";
    public TimeOnly TimeOfDay { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTimeOffset NextRunAt { get; set; }
}

/// <summary>Một tệp trong kho: cảnh quay, ảnh, giọng, nhạc hoặc bản dựng. Ghi lại thông tin bản quyền lúc lấy về.</summary>
public class MediaAsset
{
    public Guid Id { get; set; }
    public MediaKind Kind { get; set; }
    public MediaOrigin Origin { get; set; }
    public MediaStatus Status { get; set; }
    public string Title { get; set; } = "";
    /// <summary>Tương đối so với thư mục kho.</summary>
    public string FilePath { get; set; } = "";
    /// <summary>Bản 540px để xem nhanh.</summary>
    public string? PreviewPath { get; set; }
    public string? ThumbPath { get; set; }
    public string ContentType { get; set; } = "";
    public long Bytes { get; set; }
    public string? Sha256 { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public int? DurationMs { get; set; }
    public string Author { get; set; } = "";
    public string AuthorUrl { get; set; } = "";
    public string License { get; set; } = "";
    public string LicenseUrl { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string? ExternalId { get; set; }
    public string Error { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

/// <summary>Một lần thu giọng cho một cảnh. Mỗi cảnh thu được nhiều lần, đang dùng một lần.</summary>
public class VoiceTake
{
    public Guid Id { get; set; }
    public Guid VideoId { get; set; }
    /// <summary>Mã cảnh trong videos.scenes, không có khóa ngoại vì nằm trong jsonb.</summary>
    public Guid SceneId { get; set; }
    public Guid AssetId { get; set; }
    public MediaAsset? Asset { get; set; }
    /// <summary>Lời đọc đổi thì biết bản thu đã cũ.</summary>
    public string NarrationHash { get; set; } = "";
    public string VoiceName { get; set; } = "";
    public bool IsSelected { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Một clip gắn vào một cảnh. Nhiều clip một cảnh, trống duration_ms thì lấp hết phần còn lại.</summary>
public class SceneClip
{
    public Guid Id { get; set; }
    public Guid VideoId { get; set; }
    public Guid SceneId { get; set; }
    public int SortOrder { get; set; }
    public Guid AssetId { get; set; }
    public MediaAsset? Asset { get; set; }
    public int InMs { get; set; }
    public int? DurationMs { get; set; }
    public ClipFit Fit { get; set; }
    /// <summary>Vị trí giữ lại khi cắt cảnh ngang thành dọc, 0 là mép trái, 1 là mép phải.</summary>
    public double FocusX { get; set; } = 0.5;
    /// <summary>Bạn đã nhìn và xác nhận đúng loài. Nút "Đúng loài" ở prompt 16.</summary>
    public bool SpeciesOk { get; set; }
}

/// <summary>Thiết lập dựng của một video, tạo khi mở màn Dựng lần đầu.</summary>
public class EditSettings
{
    public Guid VideoId { get; set; }
    public int PauseMs { get; set; } = 250;
    public bool ShowSubtitles { get; set; } = true;
    public bool ShowOnScreenText { get; set; } = true;
    public Guid? MusicAssetId { get; set; }
    public double MusicDb { get; set; } = -20;
}

/// <summary>Một cảnh trong bản dựng, ghi lại để so với đường giữ chân sau này (prompt 19).</summary>
public record RenderScene(Guid SceneId, int Frames);

/// <summary>Một lần xuất video thành MP4. Bản nháp xem nhanh, bản cuối đăng được.</summary>
public class Render
{
    public Guid Id { get; set; }
    public Guid VideoId { get; set; }
    public Guid? JobId { get; set; }
    public RenderProfile Profile { get; set; }
    /// <summary>SHA-256 của RenderInputs: đổi khi lời, giọng, clip hay thiết lập đổi.</summary>
    public string InputHash { get; set; } = "";
    /// <summary>Có giá trị khi dựng xong.</summary>
    public Guid? AssetId { get; set; }
    public MediaAsset? Asset { get; set; }
    public string SubtitlesSrt { get; set; } = "";
    public List<RenderScene> Scenes { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Nhớ kết quả tìm cảnh 24 giờ, để đỡ tốn lượt và dùng khi kho báo hết lượt (429).</summary>
public class FootageSearch
{
    public string CacheKey { get; set; } = "";
    public string Response { get; set; } = "[]";
    public DateTimeOffset FetchedAt { get; set; }
}

/// <summary>Một người dùng của app. Chủ kênh (Owner) toàn quyền, Editor làm việc hằng ngày nhưng không
/// đổi được khóa nền tảng hay quản người dùng khác.</summary>
public class User
{
    public Guid Id { get; set; }
    /// <summary>Luôn lưu chữ thường.</summary>
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; } = UserRole.Editor;
    /// <summary>Đổi mật khẩu hay khóa người dùng thì đổi giá trị này, phiên cũ (cookie cũ) hết hiệu lực.</summary>
    public Guid SessionStamp { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DisabledAt { get; set; }
}

/// <summary>Nhật ký các việc quan trọng: đăng nhập, đăng nhập sai, đổi mật khẩu, thêm/khóa người dùng.</summary>
public class AuditLog
{
    public long Id { get; set; }
    public Guid? UserId { get; set; }
    public string Action { get; set; } = "";
    public string Target { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Thiết lập chung của app, lưu theo khóa tự do (ví dụ "tiktok.inboxEnabled" ở prompt 15).</summary>
public class AppSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "null";
}

/// <summary>Một kênh TikTok/YouTube (nhiều kênh chạy cùng app từ prompt 21).</summary>
public class Channel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Góc nhìn riêng của kênh.</summary>
    public string Angle { get; set; } = "";
    /// <summary>Thứ đăng video, 0 là Chủ nhật.</summary>
    public List<int> PostDays { get; set; } = [2, 4, 0];
    public TimeOnly PostTime { get; set; } = new(19, 0);
    /// <summary>Tốc độ đọc, tính bằng tiếng mỗi giây.</summary>
    public double Pace { get; set; } = 3.5;
    /// <summary>Tên giọng máy, rỗng là chưa chọn.</summary>
    public string TtsVoice { get; set; } = "";
    public double TtsRate { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
}

/// <summary>Số ký tự đã gửi cho giọng máy trong một tháng, để biết còn trong gói miễn phí hay không.</summary>
public class TtsUsage
{
    public string Provider { get; set; } = "";
    /// <summary>Ngày đầu tháng.</summary>
    public DateOnly Month { get; set; }
    public long Characters { get; set; }
}

/// <summary>Một tài khoản nền tảng (YouTube, TikTok) đã nối với một kênh. Khóa luôn ở dạng đã mã hóa
/// (TokenVault), không bao giờ ở dạng chữ thường trong database hay DTO.</summary>
public class ConnectedAccount
{
    public Guid Id { get; set; }
    public Guid ChannelId { get; set; }
    public Platform Platform { get; set; }
    public string ExternalId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public List<string> Scopes { get; set; } = [];
    public string AccessTokenEnc { get; set; } = "";
    public string RefreshTokenEnc { get; set; } = "";
    public DateTimeOffset AccessExpiresAt { get; set; }
    public DateTimeOffset? RefreshExpiresAt { get; set; }
    public AccountStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Một lần đăng lên một nền tảng. Mỗi video chỉ có một lần đăng còn hiệu lực trên mỗi nền tảng
/// (ux_publications_active chặn Failed/Canceled ra ngoài phạm vi chặn).</summary>
public class Publication
{
    public Guid Id { get; set; }
    public Guid VideoId { get; set; }
    public Platform Platform { get; set; }
    public PublishMode Mode { get; set; }
    public PublicationStatus Status { get; set; }
    public Guid? AccountId { get; set; }
    public Guid? RenderId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public List<string> Tags { get; set; } = [];
    public DateTimeOffset? PublishAt { get; set; }
    public bool MadeForKids { get; set; }
    public bool SyntheticMedia { get; set; }
    public bool PaidPromotion { get; set; }
    public string? ExternalId { get; set; }
    /// <summary>Địa chỉ phiên tải lên nối tiếp còn dở, đã mã hóa (TokenVault) — để nối lại thay vì tạo phiên mới.</summary>
    public string? UploadUrlEnc { get; set; }
    public string Error { get; set; } = "";
    public Guid? ConfirmedBy { get; set; }
    public DateTimeOffset ConfirmedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Một lần nhờ Claude, kèm số token và tiền (prompt 17). Running mang tiền ước tính để giữ chỗ
/// hạn mức trước khi gọi thật.</summary>
public class AiRun
{
    public Guid Id { get; set; }
    public AiTask Task { get; set; }
    /// <summary>"thu-cong" khi bạn tự dán câu trả lời, không gọi API.</summary>
    public string Model { get; set; } = "";
    public Guid? VideoId { get; set; }
    public AiRunStatus Status { get; set; }
    public long InputTokens { get; set; }
    public long CacheWriteTokens { get; set; }
    public long CacheReadTokens { get; set; }
    public long OutputTokens { get; set; }
    public int WebSearches { get; set; }
    public decimal CostUsd { get; set; }
    public string Error { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Một mốc số liệu tại một thời điểm, để so các video ở cùng tuổi (prompt 19). MetricsWriter là
/// chỗ duy nhất ghi dòng này.</summary>
public class MetricSnapshot
{
    public long Id { get; set; }
    public Guid VideoId { get; set; }
    public Platform Platform { get; set; }
    public DateTimeOffset CapturedAt { get; set; }
    /// <summary>Tính từ published_at, trống nếu chưa biết giờ đăng.</summary>
    public int? AgeHours { get; set; }
    public long? Views { get; set; }
    public long? EngagedViews { get; set; }
    public long? Likes { get; set; }
    public long? Comments { get; set; }
    public long? Shares { get; set; }
    public double? AverageViewPercentage { get; set; }
    public double? AverageViewSeconds { get; set; }
    public long? NewFollowers { get; set; }
    public bool IsManual { get; set; }
}

/// <summary>Đường giữ chân mới nhất của một video trên một nền tảng (prompt 19), mỗi lần lấy lại thay toàn bộ.</summary>
public class RetentionCurve
{
    public Guid VideoId { get; set; }
    public Platform Platform { get; set; }
    public List<RetentionPoint> Points { get; set; } = [];
    public DateTimeOffset FetchedAt { get; set; }
}

/// <summary>Một câu khẳng định trong lời đọc đã đối chiếu với một trang nguồn (prompt 18).</summary>
public class NarrationClaim
{
    public Guid Id { get; set; }
    public Guid VideoId { get; set; }
    /// <summary>Mã cảnh trong videos.scenes, không có khóa ngoại vì nằm trong jsonb.</summary>
    public Guid SceneId { get; set; }
    public string Text { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string Quote { get; set; } = "";
    /// <summary>Null là trang chưa đọc được, chưa đối chiếu được.</summary>
    public bool? QuoteFound { get; set; }
    public Verdict Verdict { get; set; }
    public string Note { get; set; } = "";
    /// <summary>Có giá trị là bạn đã tự đọc và chấp nhận dòng này.</summary>
    public DateTimeOffset? AcceptedAt { get; set; }
    /// <summary>Lời đọc của cảnh lúc kiểm chứng. Lời đọc đổi thì dòng này cũ, phải kiểm lại.</summary>
    public string NarrationHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Chữ đã lấy được từ một trang nguồn, nhớ 7 ngày (prompt 18).</summary>
public class SourcePage
{
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public int HttpStatus { get; set; }
    public DateTimeOffset FetchedAt { get; set; }
}

/// <summary>Loài đang nói tới trong ý tưởng/video, đối chiếu tên khoa học với GBIF, kèm loài dễ nhầm.</summary>
public class Species
{
    public Guid Id { get; set; }
    public string ViName { get; set; } = "";
    public string EnglishName { get; set; } = "";
    public string ScientificName { get; set; } = "";
    /// <summary>Mã GBIF của loài được chấp nhận, rỗng khi chưa đối chiếu hay GBIF không khớp.</summary>
    public string? GbifKey { get; set; }
    public string AcceptedName { get; set; } = "";
    /// <summary>Nguyên văn chữ GBIF trả về: EXACT, VARIANT, FUZZY, NONE... Rỗng là chưa đối chiếu.</summary>
    public string MatchType { get; set; } = "";
    public List<Lookalike> Lookalikes { get; set; } = [];
    /// <summary>Có giá trị khi lần gọi GBIF gần nhất thành công (dù khớp hay không).</summary>
    public DateTimeOffset? CheckedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Báo cáo một tuần (thứ Hai), tự tạo lúc 07:00 mỗi ngày nếu chưa có (prompt 20). `Numbers` tính
/// hẳn bằng SQL trong `WeeklyReportHandler`, đọc qua `WeeklyNumbers` ở tầng API.</summary>
public class WeeklyReport
{
    public Guid Id { get; set; }
    public Guid ChannelId { get; set; }
    public DateOnly WeekStart { get; set; }
    public string Numbers { get; set; } = "{}";
    public string Lessons { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Loạt video có khuôn chung (prompt 21): câu mở/câu kết quen thuộc, đánh số tập tự tăng.
/// `NextEpisode` chỉ tăng, không lùi lại khi một tập bị xóa.</summary>
public class Series
{
    public Guid Id { get; set; }
    public Guid ChannelId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Format { get; set; } = Catalog.DefaultFormat;
    public string Opening { get; set; } = "";
    public string Closing { get; set; } = "";
    public int NextEpisode { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
}
