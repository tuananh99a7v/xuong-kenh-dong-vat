using System.Security.Cryptography;

namespace XuongKenh.Api.Services.Security;

/// <summary>Mã 8 ký tự sinh một lần khi chưa có người dùng nào, để người cùng Wi-Fi không tạo trước bạn.
/// Sống theo vòng đời tiến trình: còn nguyên cho tới khi có chủ kênh hoặc app khởi động lại.</summary>
public sealed class OwnerSetupCode
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // bỏ ký tự dễ nhầm: 0/O, 1/I/L
    public string Code { get; } = Generate();

    private static string Generate()
    {
        Span<char> chars = stackalloc char[8];
        for (var i = 0; i < chars.Length; i++) chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }
}
