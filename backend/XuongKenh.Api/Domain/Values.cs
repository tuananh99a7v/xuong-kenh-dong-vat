namespace XuongKenh.Api.Domain;

// Các kiểu nhỏ được lưu dạng jsonb trong bảng cha.

public class SourceRef
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
}

public class Scene
{
    /// <summary>Lời đọc.</summary>
    public string Narration { get; set; } = "";
    public string OnScreenText { get; set; } = "";
    /// <summary>Mô tả cảnh quay cần tìm.</summary>
    public string Footage { get; set; } = "";
    /// <summary>Từ khóa tiếng Anh để tìm cảnh.</summary>
    public string Keyword { get; set; } = "";

    public Scene Copy() => new() { Narration = Narration, OnScreenText = OnScreenText, Footage = Footage, Keyword = Keyword };
}

public class FootageCredit
{
    public string Link { get; set; } = "";
    public string Author { get; set; } = "";
    public string License { get; set; } = "";
}
