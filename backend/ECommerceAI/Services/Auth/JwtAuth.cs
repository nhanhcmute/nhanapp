using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using ECommerceAI.Models.User;
using ECommerceAI.Models.Order;

namespace ECommerceAI.Services.Auth
{
    /// <summary>Giá trị role trong token, khớp user_model.Role</summary>
    public static class Roles
    {
        public const string Admin = "1";
        public const string Customer = "2";
        public const string Shipper = "3";
        public const string AdminOrShipper = Admin + "," + Shipper;
    }

    public class JwtOptions
    {
        public const int MinSecretLength = 32;

        public string Secret { get; set; } = string.Empty;
        public string Issuer { get; set; } = "petshop-api";
        public string Audience { get; set; } = "petshop-web";
        public int ExpiresHours { get; set; } = 8;

        public SymmetricSecurityKey Key => new(Encoding.UTF8.GetBytes(Secret));
    }

    public class JwtTokenService
    {
        private readonly JwtOptions _options;

        public JwtTokenService(JwtOptions options)
        {
            _options = options;
        }

        public (string Token, DateTime ExpiresAt) Create(user_model user)
        {
            var expiresAt = DateTime.UtcNow.AddHours(_options.ExpiresHours);
            var token = new JwtSecurityToken(
                issuer: _options.Issuer,
                audience: _options.Audience,
                claims: new[]
                {
                    new Claim("sub", user.Id!),
                    new Claim("name", user.Username),
                    new Claim("role", user.Role.ToString()),
                },
                notBefore: DateTime.UtcNow,
                expires: expiresAt,
                signingCredentials: new SigningCredentials(_options.Key, SecurityAlgorithms.HmacSha256));
            return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
        }
    }

    public static class AuthExtensions
    {
        /// <summary>Id người dùng lấy từ token; null nếu chưa đăng nhập</summary>
        public static string? UserId(this ClaimsPrincipal user) => user.FindFirst("sub")?.Value;

        public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(Roles.Admin);

        /// <summary>Chủ sở hữu hoặc admin. Dữ liệu của khách vãng lai (không có chủ) ai có mã cũng truy cập được.</summary>
        public static bool CanAccess(this ClaimsPrincipal user, string? ownerId) =>
            string.IsNullOrEmpty(ownerId) || user.IsAdmin() || user.UserId() == ownerId;

        /// <summary>
        /// Xem chi tiết đơn: chủ đơn, admin, hoặc shipper với đơn mình nhận / đơn đang chờ shipper.
        /// Quyền này chỉ để xem, không cho hủy hay thanh toán.
        /// </summary>
        public static bool CanViewOrder(this ClaimsPrincipal user, order_model order)
        {
            if (user.CanAccess(order.CustomerId)) return true;
            if (!user.IsInRole(Roles.Shipper)) return false;
            return string.IsNullOrEmpty(order.ShipperId)
                ? order.Status is OrderStatus.PROCESSING or OrderStatus.PAID
                : order.ShipperId == user.UserId();
        }

        /// <summary>
        /// Danh tính dùng cho giỏ hàng / đặt hàng: đã đăng nhập thì lấy id từ token (bỏ qua id client gửi),
        /// chưa đăng nhập thì chỉ được dùng sessionId.
        /// </summary>
        public static (string? CustomerId, string? SessionId) Shopper(this ClaimsPrincipal user, string? sessionId)
        {
            var id = user.UserId();
            return id != null ? (id, null) : (null, sessionId);
        }

        public static void AddJwtAuth(this WebApplicationBuilder builder)
        {
            var options = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
            if (options.Secret.Length < JwtOptions.MinSecretLength)
            {
                throw new InvalidOperationException(
                    $"Thiếu khóa ký JWT. Đặt biến môi trường Jwt__Secret (tối thiểu {JwtOptions.MinSecretLength} ký tự), " +
                    "khi chạy local thêm vào backend/.env. Xem backend/.env.example.");
            }

            builder.Services.AddSingleton(options);
            builder.Services.AddSingleton<JwtTokenService>();
            builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(jwt =>
            {
                // Giữ nguyên tên claim "sub", "role"
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = options.Issuer,
                    ValidAudience = options.Audience,
                    IssuerSigningKey = options.Key,
                    ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
                    ClockSkew = TimeSpan.FromMinutes(1),
                    NameClaimType = "name",
                    RoleClaimType = "role",
                };
                // Trả lỗi cùng định dạng { status, message } như các API khác
                jwt.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        await WriteError(context.Response, 401, "Vui lòng đăng nhập lại");
                    },
                    OnForbidden = context => WriteError(context.Response, 403, "Bạn không có quyền thực hiện thao tác này"),
                };
            });
            builder.Services.AddAuthorization();
        }

        /// <summary>
        /// Có gửi token nhưng token sai/hết hạn thì trả 401 ở mọi API, kể cả API công khai,
        /// để người dùng không bị âm thầm coi như khách.
        /// </summary>
        public static void RejectInvalidTokens(this WebApplication app) =>
            app.Use(async (context, next) =>
            {
                var header = context.Request.Headers.Authorization.ToString();
                if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) && context.User.Identity?.IsAuthenticated != true)
                {
                    await WriteError(context.Response, 401, "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại");
                    return;
                }
                await next();
            });

        private static Task WriteError(HttpResponse response, int status, string message)
        {
            response.StatusCode = status;
            return response.WriteAsJsonAsync(new { status, message, data = (object?)null });
        }
    }
}
