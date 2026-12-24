using XuongKenh.Api.Data;

namespace XuongKenh.Api.Services.Media;

/// <summary>Tệp đang được một video dùng thì không xóa được. Một chỗ duy nhất: prompt 05, 06, 07
/// thêm bảng của mình (voice_takes, scene_clips, renders) vào đây.</summary>
public static class MediaUsage
{
    public static Task<List<Guid>> VideosUsingAsync(AppDbContext db, Guid mediaId, CancellationToken ct) =>
        Task.FromResult(new List<Guid>());
}
