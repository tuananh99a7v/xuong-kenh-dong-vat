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

    public bool IsEmpty => Url == "" && Views is null && Retention is null && Likes is null && NewFollowers is null;
}

/// <summary>Một kênh TikTok/YouTube. Hiện chỉ dùng kênh đầu tiên, màn quản lý nhiều kênh ở prompt 21.</summary>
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
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
}
