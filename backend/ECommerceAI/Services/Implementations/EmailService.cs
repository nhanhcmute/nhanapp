using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
using ECommerceAI.Services.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ECommerceAI.Services.Implementations
{
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailService> _logger;
        private readonly IHttpClientFactory _httpFactory;

        private readonly bool _isDevelopment;

        public EmailService(IConfiguration configuration, ILogger<EmailService> logger, IHttpClientFactory httpFactory, IHostEnvironment environment)
        {
            _configuration = configuration;
            _logger = logger;
            _httpFactory = httpFactory;
            _isDevelopment = environment.IsDevelopment();
        }

        public async Task<bool> SendOTPEmailAsync(string email, string otpCode, string type)
        {
            // OTP là bí mật xác thực: ai đọc được log là chiếm được tài khoản. Chỉ in ra khi chạy Development
            // (để test không cần hộp thư); môi trường khác tuyệt đối không ghi mã vào log/console.
            if (_isDevelopment)
            {
                _logger.LogInformation("[DEV ONLY] OTP cho {Email} ({Type}): {OTP}", email, type, otpCode);
            }
            else
            {
                _logger.LogInformation("Gửi OTP {Type} tới {Email}", type, email);
            }

            var subject = type == "signup"
                ? "Xác thực đăng ký tài khoản - Nhân's Pet Haven"
                : "Xác thực đặt lại mật khẩu - Nhân's Pet Haven";

            var intro = type == "signup"
                ? "<h2>Chào mừng đến với Nhân's Pet Haven!</h2><p>Mã OTP xác thực đăng ký tài khoản của bạn là:</p>"
                : "<h2>Đặt lại mật khẩu</h2><p>Mã OTP để đặt lại mật khẩu của bạn là:</p>";
            var outro = type == "signup"
                ? "Nếu bạn không yêu cầu mã này, vui lòng bỏ qua email này."
                : "Nếu bạn không yêu cầu đặt lại mật khẩu, vui lòng bỏ qua email này.";

            var body = $@"
<html>
<body style='font-family: Arial, sans-serif;'>
    {intro}
    <h1 style='color: #ff5f6d; font-size: 32px; letter-spacing: 5px;'>{otpCode}</h1>
    <p>Mã này sẽ hết hạn sau <strong>1 phút</strong>.</p>
    <p>{outro}</p>
    <hr>
    <p style='color: #666; font-size: 12px;'>Trân trọng,<br>Đội ngũ Nhân's Pet Haven</p>
</body>
</html>";

            return await SendAsync(email, subject, body);
        }

        /// <summary>
        /// Gửi mail: ưu tiên Brevo/Mailjet (HTTPS, không phụ thuộc cổng SMTP hay bị chặn), không có thì dùng SMTP.
        /// Chưa cấu hình gì thì chỉ ghi log và coi như thành công để môi trường dev vẫn chạy.
        /// </summary>
        public async Task<bool> SendAsync(string email, string subject, string body)
        {
            try
            {
                var smtpHost = _configuration["EmailSettings:SmtpHost"] ?? "smtp.gmail.com";
                var smtpPort = int.Parse(_configuration["EmailSettings:SmtpPort"] ?? "587");
                var smtpUsername = _configuration["EmailSettings:SmtpUsername"];
                var smtpPassword = _configuration["EmailSettings:SmtpPassword"];
                var fromEmail = _configuration["EmailSettings:FromEmail"] ?? smtpUsername;
                var fromName = _configuration["EmailSettings:FromName"] ?? "Nhân's Pet Haven";

                var brevoKey = _configuration["Brevo:ApiKey"];
                var useBrevo = !string.IsNullOrWhiteSpace(brevoKey);
                var mjKey = _configuration["Mailjet:ApiKey"];
                var mjSecret = _configuration["Mailjet:SecretKey"];
                var useMailjet = !string.IsNullOrWhiteSpace(mjKey) && !string.IsNullOrWhiteSpace(mjSecret);

                if (!useBrevo && !useMailjet && (string.IsNullOrEmpty(smtpUsername) || string.IsNullOrEmpty(smtpPassword)))
                {
                    _logger.LogWarning("Chưa cấu hình email, bỏ qua việc gửi tới {Email}: {Subject}", email, subject);
                    return true;
                }

                if (useBrevo)
                {
                    var http = _httpFactory.CreateClient();
                    http.Timeout = TimeSpan.FromSeconds(20);
                    using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
                    req.Headers.Add("api-key", brevoKey);
                    req.Content = JsonContent.Create(new
                    {
                        sender = new { name = fromName, email = fromEmail },
                        to = new[] { new { email } },
                        subject,
                        htmlContent = body,
                    });
                    using var resp = await http.SendAsync(req);
                    if (!resp.IsSuccessStatusCode)
                    {
                        _logger.LogError("Brevo trả {Status}: {Body}", (int)resp.StatusCode, await resp.Content.ReadAsStringAsync());
                        return false;
                    }
                    _logger.LogInformation("Đã gửi email qua Brevo tới {Email}", email);
                    return true;
                }

                if (useMailjet)
                {
                    var http = _httpFactory.CreateClient();
                    http.Timeout = TimeSpan.FromSeconds(20);
                    using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.mailjet.com/v3.1/send");
                    req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
                        "Basic", Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{mjKey}:{mjSecret}")));
                    req.Content = JsonContent.Create(new
                    {
                        Messages = new[]
                        {
                            new
                            {
                                From = new { Email = fromEmail, Name = fromName },
                                To = new[] { new { Email = email } },
                                Subject = subject,
                                HTMLPart = body,
                            }
                        }
                    });
                    using var resp = await http.SendAsync(req);
                    if (!resp.IsSuccessStatusCode)
                    {
                        _logger.LogError("Mailjet trả {Status}: {Body}", (int)resp.StatusCode, await resp.Content.ReadAsStringAsync());
                        return false;
                    }
                    _logger.LogInformation("Đã gửi email qua Mailjet tới {Email}", email);
                    return true;
                }

                using (var client = new SmtpClient(smtpHost, smtpPort))
                {
                    client.EnableSsl = true;
                    client.Credentials = new NetworkCredential(smtpUsername, smtpPassword);

                    using var message = new MailMessage();
                    message.From = new MailAddress(fromEmail!, fromName);
                    message.To.Add(email);
                    message.Subject = subject;
                    message.Body = body;
                    message.IsBodyHtml = true;
                    await client.SendMailAsync(message);
                }

                _logger.LogInformation("Đã gửi email qua SMTP tới {Email}", email);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi gửi email tới {Email}", email);
                return false;
            }
        }
    }
}
