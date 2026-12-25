using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Services.Platforms;

public record VideoMetadata(string Title, string Description, List<string> Tags, bool MadeForKids, bool SyntheticMedia,
    bool PaidPromotion, string PrivacyStatus, DateTimeOffset? PublishAt);

public record ChunkUploadResult(bool Completed, string? ExternalId);

/// <summary>Kết quả hỏi lại một phiên tải lên nối tiếp đang dở. SessionExpired thì phải tạo phiên mới.</summary>
public record ResumeInfo(bool SessionExpired, long ReceivedBytes, string? ExternalId);

public record RemoteVideoStatus(string PrivacyStatus, string UploadStatus, DateTimeOffset? PublishedAt);

/// <summary>Tải video lên và theo dõi trạng thái công khai. Tách khỏi IPlatformAuth vì chỉ YouTube cần giao
/// thức tải lên nối tiếp này — TikTok (prompt 15) dùng cơ chế khác hẳn.</summary>
public interface IVideoPublisher
{
    Platform Platform { get; }

    Task<string> CreateUploadSessionAsync(string accessToken, VideoMetadata metadata, long fileSizeBytes, CancellationToken ct);

    /// <summary>Gửi đúng một đoạn. offset/chunk.Length phải khớp đúng byte kế tiếp phía máy chủ đang chờ.</summary>
    Task<ChunkUploadResult> UploadChunkAsync(string accessToken, string uploadUrl, byte[] chunk, long offset, long totalSize, CancellationToken ct);

    /// <summary>Hỏi đã nhận tới đâu, không gửi thêm byte nào — dùng khi nối lại một phiên bị đứt giữa chừng.</summary>
    Task<ResumeInfo> QueryResumeAsync(string accessToken, string uploadUrl, long totalSize, CancellationToken ct);

    /// <summary>Null khi video không còn thấy (đã bị xóa khỏi YouTube).</summary>
    Task<RemoteVideoStatus?> GetStatusAsync(string accessToken, string externalId, CancellationToken ct);

    Task SetPrivateNoScheduleAsync(string accessToken, string externalId, CancellationToken ct);
}
