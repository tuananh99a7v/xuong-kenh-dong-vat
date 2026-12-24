namespace XuongKenh.Api.Services.Media;

/// <summary>Gốc kho nằm trên đĩa. Mọi đường dẫn tương đối lưu trong database phải đi qua Resolve để không bao giờ đi ra ngoài gốc.</summary>
public interface IMediaStore
{
    string Root { get; }
    string TempDirectory { get; }
    /// <summary>Đoạn MP4 từng cảnh đã dựng, đặt tên theo băm để dùng lại giữa các lần xuất (docs/06 mục 7).</summary>
    string SegmentsDirectory { get; }

    /// <summary>Đường dẫn tương đối {2 ký tự đầu của mã}/{mã}{hậu tố}.{đuôi}, ví dụ hậu tố "-preview", "-thumb".</summary>
    string RelativePath(Guid id, string suffix, string extension);

    /// <summary>Đường dẫn tuyệt đối từ một đường dẫn tương đối. Ném lỗi nếu đường dẫn đi ra ngoài gốc kho.</summary>
    string Resolve(string relativePath);

    void Delete(string? relativePath);
}

public class MediaStore : IMediaStore
{
    public string Root { get; }
    public string TempDirectory { get; }
    public string SegmentsDirectory { get; }

    public MediaStore(IConfiguration config, IHostEnvironment env)
    {
        var configured = config["MediaRoot"] ?? throw new InvalidOperationException("Thiếu cấu hình MediaRoot");
        Root = Path.GetFullPath(configured, env.ContentRootPath);
        TempDirectory = Path.Combine(Root, "tam");
        Directory.CreateDirectory(TempDirectory);
        SegmentsDirectory = Path.Combine(Root, "doan");
        Directory.CreateDirectory(SegmentsDirectory);
    }

    public string RelativePath(Guid id, string suffix, string extension)
    {
        var hex = id.ToString("N");
        return $"{hex[..2]}/{hex}{suffix}.{extension}";
    }

    public string Resolve(string relativePath)
    {
        var full = Path.GetFullPath(Path.Combine(Root, relativePath));
        if (full != Root && !full.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Đường dẫn tệp đi ra ngoài kho");
        return full;
    }

    public void Delete(string? relativePath)
    {
        if (string.IsNullOrEmpty(relativePath)) return;
        var full = Resolve(relativePath);
        if (File.Exists(full)) File.Delete(full);
    }
}
