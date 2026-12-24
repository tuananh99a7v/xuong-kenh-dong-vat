namespace XuongKenh.Api.Services.Voice;

public record TtsVoiceInfo(string ShortName, string DisplayName, string Locale, string Gender);

/// <param name="Characters">Số ký tự đã gửi đi, để cộng vào tts_usage.</param>
public record TtsAudio(byte[] Bytes, int Characters);

public class TtsUnauthorizedException(string message) : Exception(message);

public class TtsRateLimitException(string message) : Exception(message);

/// <summary>Một nhà cung cấp giọng máy. Azure là bản đầu, thêm nhà khác thì cài lại giao diện này.</summary>
public interface ITtsProvider
{
    string Name { get; }
    bool IsEnabled { get; }
    Task<List<TtsVoiceInfo>> ListVoicesAsync(CancellationToken ct);
    /// <param name="rate">0.5 đến 2, 1 là tốc độ bình thường.</param>
    Task<TtsAudio> SynthesizeAsync(string text, string voice, double rate, CancellationToken ct);
}
