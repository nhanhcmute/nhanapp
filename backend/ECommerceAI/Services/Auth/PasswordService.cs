using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using ECommerceAI.Models.User;

namespace ECommerceAI.Services.Auth
{
    /// <summary>
    /// Lưu mật khẩu dạng hash (PBKDF2 của ASP.NET Identity), có tiền tố "v1:".
    /// Tài khoản cũ còn lưu chữ thường vẫn đăng nhập được và được chuyển sang hash ngay lần đó.
    /// </summary>
    public static class PasswordService
    {
        private const string Prefix = "v1:";
        private static readonly PasswordHasher<user_model> Hasher = new();

        public static string Hash(string password) => Prefix + Hasher.HashPassword(null!, password);

        /// <param name="needsUpgrade">true khi mật khẩu đúng nhưng cần lưu lại dưới dạng hash mới</param>
        public static bool Verify(string stored, string password, out bool needsUpgrade)
        {
            needsUpgrade = false;
            if (string.IsNullOrEmpty(stored)) return false;

            if (!stored.StartsWith(Prefix, StringComparison.Ordinal))
            {
                needsUpgrade = CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(password));
                return needsUpgrade;
            }

            var result = Hasher.VerifyHashedPassword(null!, stored[Prefix.Length..], password);
            needsUpgrade = result == PasswordVerificationResult.SuccessRehashNeeded;
            return result != PasswordVerificationResult.Failed;
        }
    }
}
