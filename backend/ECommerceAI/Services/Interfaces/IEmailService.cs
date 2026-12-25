namespace ECommerceAI.Services.Interfaces
{
    public interface IEmailService
    {
        Task<bool> SendOTPEmailAsync(string email, string otpCode, string type);

        /// <summary>Gửi một email HTML bất kỳ (nhắc lịch chăm sóc, sự kiện...). Trả false nếu gửi lỗi.</summary>
        Task<bool> SendAsync(string toEmail, string subject, string htmlBody);
    }
}
