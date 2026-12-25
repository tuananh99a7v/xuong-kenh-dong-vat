namespace XuongKenh.Api.Domain;

/// <summary>Các mã phân loại dùng chung giữa database, API và giao diện.</summary>
public static class Catalog
{
    public static readonly string[] Groups = ["viet-nam", "bien", "thu", "chim", "con-trung", "bo-sat-luong-cu"];

    public static readonly string[] Formats = ["su-that", "hieu-lam", "hanh-vi", "so-sanh", "bao-ton"];

    public const string DefaultGroup = "thu";
    public const string DefaultFormat = "su-that";

    /// <summary>Kiểu câu mở đầu, chọn ở màn Kịch bản (prompt 19). Rỗng là chưa chọn.</summary>
    public static readonly string[] HookTypes = ["cau-hoi", "su-that-nguoc", "con-so", "canh-la", "loi-ke"];

    /// <summary>Mã các mục kiểm tra trước khi đăng; phải khớp với CHECKS ở frontend/src/app/core/catalog.ts.
    /// Backend tự kiểm tra lại, không chỉ tin riêng giao diện, vì đây là cổng chặn trước khi đăng thật.</summary>
    public static readonly string[] PrePublishChecks = ["loai", "sai", "nguon", "rieng", "ai", "thu", "tat"];
}

public enum IdeaOrigin { Seed, Me, Claude }

public enum VideoStage { Idea, Writing, Production, Ready, Posted }

public enum Platform { YouTube, TikTok }

public enum JobStatus { Queued, Running, Done, Failed, Canceled }

public enum MediaKind { Video, Image, Audio, Render }
public enum MediaOrigin { Upload, Recording, Tts, Pexels, Pixabay, Commons, Render }
public enum MediaStatus { Processing, Ready, Failed }

public enum RenderProfile { Draft, Final }

public enum UserRole { Owner, Editor }

public enum AccountStatus { Active, NeedsLogin }

public enum PublishMode { Schedule, Now, Inbox }

public enum PublicationStatus { Queued, Uploading, Processing, Scheduled, Inbox, Published, Failed, Canceled }

/// <summary>Loại việc nhờ Claude. Report (20) thêm sau.</summary>
public enum AiTask { Script, Hooks, Ideas, Names, Verify }

/// <summary>Running mang tiền ước tính để giữ chỗ hạn mức, xem Services/Ai/AiBudgetService.cs.</summary>
public enum AiRunStatus { Running, Done, Failed }

/// <summary>Kết quả đối chiếu một câu khẳng định với nguồn (prompt 18).</summary>
public enum Verdict { Supported, Partial, Missing, Wrong }
