using Microsoft.AspNetCore.DataProtection;

namespace XuongKenh.Api.Services.Security;

/// <summary>Mã hóa/giải mã khóa OAuth của các nền tảng trước khi ghi database (docs/08 mục 4). Dùng riêng
/// mục đích "platform-tokens" của Data Protection, cùng bộ khóa với cookie đăng nhập nhưng không lẫn vào
/// nhau — mất thư mục khóa thì phải nối lại tài khoản, không ảnh hưởng gì tới mật khẩu người dùng.</summary>
public class TokenVault(IDataProtectionProvider provider)
{
    private readonly IDataProtector protector = provider.CreateProtector("platform-tokens");

    public string Protect(string plainToken) => protector.Protect(plainToken);
    public string Unprotect(string encryptedToken) => protector.Unprotect(encryptedToken);
}
