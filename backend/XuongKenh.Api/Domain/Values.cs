namespace XuongKenh.Api.Domain;

// Các kiểu nhỏ được lưu dạng jsonb trong bảng cha.

public class SourceRef
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
}

public class Scene
{
    /// <summary>Mã riêng để giọng và clip gắn đúng cảnh dù thứ tự đổi.</summary>
    public Guid Id { get; set; }
    /// <summary>Lời đọc.</summary>
    public string Narration { get; set; } = "";
    public string OnScreenText { get; set; } = "";
    /// <summary>Mô tả cảnh quay cần tìm.</summary>
    public string Footage { get; set; } = "";
    /// <summary>Từ khóa tiếng Anh để tìm cảnh.</summary>
    public string Keyword { get; set; } = "";

    public Scene Copy() => new() { Id = Guid.CreateVersion7(), Narration = Narration, OnScreenText = OnScreenText, Footage = Footage, Keyword = Keyword };
}

public class FootageCredit
{
    public string Link { get; set; } = "";
    public string Author { get; set; } = "";
    public string License { get; set; } = "";
}

/// <summary>Loài dễ nhầm với loài đang nói tới, và cách phân biệt.</summary>
public class Lookalike
{
    public string Name { get; set; } = "";
    public string HowToTell { get; set; } = "";
}
