using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ECommerceAI.Models.User;
using ECommerceAI.Models.Auth;
using ECommerceAI.Models.Address;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Interfaces;
using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;

namespace ECommerceAI.Controllers
{
    [ApiController]
    [Route("user.ctr")]
    public class user_controller : ControllerBase
    {
        private readonly IUserRepo _userRepo;
        private readonly IOTPCacheService _otpCache;
        private readonly IEmailService _emailService;
        private readonly ILogger<user_controller> _logger;
        private readonly IConfiguration _configuration;
        private readonly IAddressRepo _addressRepo;
        private readonly JwtTokenService _tokens;
        private readonly IMemoryCache _cache;

        // Sau khi xác thực OTP, người dùng có 10 phút để hoàn tất đăng ký / đặt lại mật khẩu
        private static readonly TimeSpan VerifiedLifetime = TimeSpan.FromMinutes(10);
        private static string SignupKey(string email) => $"verified_signup_{email.ToLowerInvariant()}";
        private static string ResetKey(string token) => $"reset_password_{token}";



        public user_controller(
            IUserRepo userRepo,
            IOTPCacheService otpCache,
            IAddressRepo addressRepo,
            IEmailService emailService,
            ILogger<user_controller> logger,
            IConfiguration configuration,
            JwtTokenService tokens,
            IMemoryCache cache)
        {
            _userRepo = userRepo;
            _addressRepo = addressRepo;
            _otpCache = otpCache;
            _emailService = emailService;
            _logger = logger;
            _configuration = configuration;
            _tokens = tokens;
            _cache = cache;
        }

        /// <summary>
        /// Đăng nhập
        /// POST /user.ctr/login
        /// Body: { "username": "...", "password": "..." }
        /// </summary>
        [HttpPost("login")]
        public async Task<IActionResult> login([FromBody] login_request request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.username) || string.IsNullOrWhiteSpace(request.password))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Vui lòng nhập tên đăng nhập và mật khẩu!",
                        data = (object?)null
                    });
                }

                var user = await _userRepo.GetByUsernameAsync(request.username);
                var needsUpgrade = false;

                if (user == null || !PasswordService.Verify(user.Password, request.password, out needsUpgrade))
                {
                    return Unauthorized(new
                    {
                        status = 401,
                        message = "Sai tên đăng nhập hoặc mật khẩu!",
                        data = (object?)null
                    });
                }

                // Mật khẩu cũ lưu chữ thường được chuyển sang hash
                if (needsUpgrade)
                {
                    await _userRepo.UpdatePasswordAsync(user.Username, PasswordService.Hash(request.password));
                }

                // Update last login
                await _userRepo.UpdateLastLoginAsync(user.Id!);

                // Return user info (không trả password) kèm token
                var (token, expiresAt) = _tokens.Create(user);
                var response = new login_response
                {
                    id = user.Id!,
                    name = user.Name,
                    email = user.Email,
                    username = user.Username,
                    role = user.Role,
                    lastLogin = DateTime.UtcNow,
                    token = token,
                    expiresAt = expiresAt
                };

                return Ok(new
                {
                    status = 200,
                    message = "Đăng nhập thành công!",
                    data = response
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during login for username: {Username}", request.username);
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi đăng nhập!",
                    data = (object?)null
                });
            }
        }

        [Authorize]
        [HttpPost("getUserLogin")]
        public async Task<IActionResult> getUserLogin([FromBody] JsonElement body, CancellationToken ct)
        {
            try
            {
                string? id = body.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
                string? username = body.TryGetProperty("username", out var userProp) ? userProp.GetString() : null;

                if (!User.IsAdmin())
                {
                    id = User.UserId();
                    username = null;
                }

                if (string.IsNullOrWhiteSpace(id) && string.IsNullOrWhiteSpace(username))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Vui lòng truyền id hoặc username!",
                        data = (object?)null
                    });
                }

                // 1) Tìm user theo id/username
                var user = !string.IsNullOrWhiteSpace(id)
                    ? await _userRepo.FindByIdAsync(id!, ct)
                    : await _userRepo.FindByUsernameAsync(username!, ct);

                if (user == null)
                {
                    return NotFound(new
                    {
                        status = 404,
                        message = "Không tìm thấy người dùng!",
                        data = (object?)null
                    });
                }

                // 2) Lấy danh sách địa chỉ theo user.Id
                var addressList = await _addressRepo.FindByUserIdAsync(user.Id!, ct)
                                  ?? new List<address_model>();

                // 3) Map ra NEW user_model để trả về (ẩn password)
                var res = new user_model
                {
                    Id = user.Id,
                    Name = user.Name,
                    Email = user.Email,
                    Username = user.Username,
                    Password = string.Empty,       // NOTE: không trả password
                    Phone = user.Phone,
                    Birthday = user.Birthday,
                    Role = user.Role,
                    CreatedAt = user.CreatedAt,
                    UpdatedAt = user.UpdatedAt,
                    LastLogin = user.LastLogin,
                    address = addressList
                };

                return Ok(new
                {
                    status = 200,
                    message = "Lấy thông tin đăng nhập thành công!",
                    data = res
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getUserLogin body={@Body}", body.ToString());
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi lấy thông tin người dùng!",
                    data = (object?)null
                });
            }
        }






        /// <summary>
        /// Đăng ký tài khoản mới (yêu cầu đã verify OTP)
        /// POST /user.ctr/signup
        /// Body: { "name": "...", "email": "...", "username": "...", "password": "..." }
        /// </summary>
        [HttpPost("signup")]
        public async Task<IActionResult> signup([FromBody] signup_request request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.name) ||
                    string.IsNullOrWhiteSpace(request.email) ||
                    string.IsNullOrWhiteSpace(request.username) ||
                    string.IsNullOrWhiteSpace(request.password))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Vui lòng điền đầy đủ thông tin!",
                        data = (object?)null
                    });
                }

                // Kiểm tra username đã tồn tại
                if (await _userRepo.IsUsernameExistsAsync(request.username))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Tên đăng nhập đã tồn tại!",
                        data = (object?)null
                    });
                }

                // Kiểm tra email đã tồn tại
                if (await _userRepo.IsEmailExistsAsync(request.email))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Email này đã được sử dụng!",
                        data = (object?)null
                    });
                }

                if (!_cache.TryGetValue(SignupKey(request.email), out _))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Vui lòng xác thực OTP của email trước khi đăng ký!",
                        data = (object?)null
                    });
                }

                // Tạo user mới
                var newUser = new user_model
                {
                    Name = request.name,
                    Email = request.email,
                    Username = request.username,
                    Password = PasswordService.Hash(request.password),
                    Role = 2// Default role
                };

                var createdUser = await _userRepo.CreateAsync(newUser);

                // Xóa OTP khỏi cache sau khi signup thành công
                _otpCache.RemoveOTP(request.email, "signup");
                _cache.Remove(SignupKey(request.email));

                var response = new login_response
                {
                    id = createdUser.Id!,
                    name = createdUser.Name,
                    email = createdUser.Email,
                    username = createdUser.Username,
                    role = createdUser.Role,
                    lastLogin = null
                };

                return Ok(new
                {
                    status = 200,
                    message = "Đăng ký thành công!",
                    data = response
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during signup for username: {Username}", request.username);
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi đăng ký!",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Quên mật khẩu - Bước 1: Kiểm tra thông tin và gửi OTP
        /// POST /user.ctr/forgot_password
        /// Body: { "username": "...", "email": "..." }
        /// </summary>
        [HttpPost("forgot_password")]
        public async Task<IActionResult> forgot_password([FromBody] forgot_password_request request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.username) || string.IsNullOrWhiteSpace(request.email))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Vui lòng nhập tên đăng nhập và email!",
                        data = (object?)null
                    });
                }

                var user = await _userRepo.GetByUsernameAsync(request.username);

                if (user == null || user.Email != request.email)
                {
                    return NotFound(new
                    {
                        status = 404,
                        message = "Thông tin tài khoản hoặc email không đúng!",
                        data = (object?)null
                    });
                }

                // Tạo OTP mới
                var otpCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(); // 6 chữ số

                // Lưu OTP vào Memory Cache (tự động xóa sau 1 phút)
                _otpCache.SetOTP(request.email, otpCode, "forgot_password", TimeSpan.FromMinutes(1));

                // Gửi email OTP
                await _emailService.SendOTPEmailAsync(request.email, otpCode, "forgot_password");

                return Ok(new
                {
                    status = 200,
                    message = "Mã OTP đã được gửi đến email của bạn!",
                    data = new { email = user.Email }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during forgot_password for username: {Username}", request.username);
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi xử lý yêu cầu!",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Đặt lại mật khẩu - Bước 3 (sau khi verify OTP)
        /// POST /user.ctr/reset_password
        /// Body: { "username": "...", "new_password": "..." }
        /// </summary>
        [HttpPost("reset_password")]
        public async Task<IActionResult> reset_password([FromBody] reset_password_request request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.username) || string.IsNullOrWhiteSpace(request.new_password))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Vui lòng nhập tên đăng nhập và mật khẩu mới!",
                        data = (object?)null
                    });
                }

                var user = await _userRepo.GetByUsernameAsync(request.username);

                if (user == null)
                {
                    return NotFound(new
                    {
                        status = 404,
                        message = "Người dùng không tồn tại!",
                        data = (object?)null
                    });
                }

                // Chỉ đổi được khi vừa xác thực OTP gửi về đúng email của tài khoản này
                if (!_cache.TryGetValue(ResetKey(request.reset_token), out string? verifiedEmail) ||
                    !string.Equals(verifiedEmail, user.Email, StringComparison.OrdinalIgnoreCase))
                {
                    return StatusCode(403, new
                    {
                        status = 403,
                        message = "Phiên đặt lại mật khẩu không hợp lệ hoặc đã hết hạn, vui lòng xác thực OTP lại!",
                        data = (object?)null
                    });
                }

                // Update password
                var success = await _userRepo.UpdatePasswordAsync(request.username, PasswordService.Hash(request.new_password));

                if (!success)
                {
                    return StatusCode(500, new
                    {
                        status = 500,
                        message = "Đã xảy ra lỗi khi cập nhật mật khẩu!",
                        data = (object?)null
                    });
                }

                // Xóa OTP khỏi cache sau khi reset thành công
                _otpCache.RemoveOTP(user.Email, "forgot_password");
                _cache.Remove(ResetKey(request.reset_token));

                return Ok(new
                {
                    status = 200,
                    message = "Mật khẩu của bạn đã được thay đổi thành công!",
                    data = true
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during reset_password for username: {Username}", request.username);
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi cập nhật mật khẩu!",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Kiểm tra username có tồn tại không
        /// POST /user.ctr/check_username
        /// Body: { "username": "..." }
        /// </summary>
        [HttpPost("check_username")]
        public async Task<IActionResult> check_username([FromBody] string username)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(username))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Username không được để trống!",
                        data = (object?)null
                    });
                }

                var exists = await _userRepo.IsUsernameExistsAsync(username);

                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = new { exists }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking username: {Username}", username);
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi!",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Kiểm tra email có tồn tại không
        /// POST /user.ctr/check_email
        /// Body: { "email": "..." }
        /// </summary>
        [HttpPost("check_email")]
        public async Task<IActionResult> check_email([FromBody] string email)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(email))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Email không được để trống!",
                        data = (object?)null
                    });
                }

                var exists = await _userRepo.IsEmailExistsAsync(email);

                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = new { exists }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking email: {Email}", email);
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi!",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Gửi OTP qua email
        /// POST /user.ctr/send_otp
        /// Body: { "email": "...", "type": "signup" | "forgot_password", "username": "..." (optional, cho forgot_password) }
        /// </summary>
        [HttpPost("send_otp")]
        public async Task<IActionResult> send_otp([FromBody] send_otp_request request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.email) || string.IsNullOrWhiteSpace(request.type))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Vui lòng nhập email và loại xác thực!",
                        data = (object?)null
                    });
                }

                if (request.type != "signup" && request.type != "forgot_password")
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Loại xác thực không hợp lệ!",
                        data = (object?)null
                    });
                }

                if (!System.Net.Mail.MailAddress.TryCreate(request.email.Trim(), out var parsedEmail)
                    || parsedEmail.Address != request.email.Trim()
                    || !parsedEmail.Host.Contains('.'))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Email không hợp lệ (thiếu @ hoặc tên miền)!",
                        data = (object?)null
                    });
                }

                // Kiểm tra cho signup
                if (request.type == "signup")
                {
                    if (await _userRepo.IsEmailExistsAsync(request.email))
                    {
                        return BadRequest(new
                        {
                            status = 400,
                            message = "Email này đã được sử dụng!",
                            data = (object?)null
                        });
                    }
                }
                // Kiểm tra cho forgot_password
                else if (request.type == "forgot_password")
                {
                    if (string.IsNullOrWhiteSpace(request.username))
                    {
                        return BadRequest(new
                        {
                            status = 400,
                            message = "Vui lòng nhập tên đăng nhập!",
                            data = (object?)null
                        });
                    }

                    var user = await _userRepo.GetByUsernameAsync(request.username);
                    if (user == null || user.Email != request.email)
                    {
                        return NotFound(new
                        {
                            status = 404,
                            message = "Thông tin tài khoản hoặc email không đúng!",
                            data = (object?)null
                        });
                    }
                }

                // Tạo OTP mới (6 chữ số)
                var otpCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(); // 6 chữ số

                // Lưu OTP vào Memory Cache (tự động xóa sau 1 phút)
                _otpCache.SetOTP(request.email, otpCode, request.type, TimeSpan.FromMinutes(1));

                // Gửi email OTP
                var emailSent = await _emailService.SendOTPEmailAsync(request.email, otpCode, request.type);

                if (!emailSent)
                {
                    _logger.LogWarning("Failed to send OTP email to {Email}", request.email);
                    return StatusCode(502, new
                    {
                        status = 502,
                        message = "Không gửi được email OTP. Vui lòng kiểm tra lại địa chỉ email!",
                        data = (object?)null
                    });
                }

                return Ok(new
                {
                    status = 200,
                    message = "Mã OTP đã được gửi đến email của bạn!",
                    data = new { email = request.email }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sending OTP to {Email}", request.email);
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi gửi OTP!",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Xác thực OTP
        /// POST /user.ctr/verify_otp
        /// Body: { "email": "...", "otpCode": "...", "type": "signup" | "forgot_password" }
        /// </summary>
        [HttpPost("verify_otp")]
        public async Task<IActionResult> verify_otp([FromBody] verify_otp_request request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.email) ||
                    string.IsNullOrWhiteSpace(request.otpCode) ||
                    string.IsNullOrWhiteSpace(request.type))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Vui lòng điền đầy đủ thông tin!",
                        data = (object?)null
                    });
                }

                if (request.type != "signup" && request.type != "forgot_password")
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Loại xác thực không hợp lệ!",
                        data = (object?)null
                    });
                }

                // Verify và xóa OTP từ cache
                var isValid = _otpCache.VerifyAndRemoveOTP(request.email, request.otpCode, request.type);

                if (!isValid)
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Mã OTP không đúng hoặc đã hết hạn!",
                        data = (object?)null
                    });
                }

                // Ghi nhớ trên server là email này đã xác thực; quên mật khẩu thì cấp thêm mã dùng một lần
                string? resetToken = null;
                if (request.type == "signup")
                {
                    _cache.Set(SignupKey(request.email), true, VerifiedLifetime);
                }
                else
                {
                    resetToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                    _cache.Set(ResetKey(resetToken), request.email, VerifiedLifetime);
                }

                return Ok(new
                {
                    status = 200,
                    message = "Xác thực OTP thành công!",
                    data = new { email = request.email, verified = true, resetToken }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error verifying OTP for {Email}", request.email);
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi xác thực OTP!",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Đếm tổng số khách hàng (không tính tài khoản admin) - dùng cho Quick Stats trang admin
        /// </summary>
        [Authorize(Roles = Roles.Admin)]
        [HttpPost("count_customers")]
        public async Task<IActionResult> count_customers()
        {
            try
            {
                var count = await _userRepo.CountCustomersAsync();
                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = new { count }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error counting customers");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi đếm số khách hàng",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Đổi mật khẩu khi đang đăng nhập
        /// POST /user.ctr/change_password
        /// </summary>
        [Authorize]
        [HttpPost("change_password")]
        public async Task<IActionResult> change_password([FromBody] change_password_request request)
        {
            if (string.IsNullOrWhiteSpace(request.new_password) || request.new_password.Length < 8)
            {
                return BadRequest(new { status = 400, message = "Mật khẩu mới phải có ít nhất 8 ký tự!", code = "weak_password", data = (object?)null });
            }

            var user = await _userRepo.GetByIdAsync(User.UserId()!);
            if (user == null)
            {
                return NotFound(new { status = 404, message = "Người dùng không tồn tại!", data = (object?)null });
            }

            if (!PasswordService.Verify(user.Password, request.old_password, out _))
            {
                return BadRequest(new { status = 400, message = "Mật khẩu cũ không đúng!", code = "wrong_password", data = (object?)null });
            }

            await _userRepo.UpdatePasswordAsync(user.Username, PasswordService.Hash(request.new_password));
            return Ok(new { status = 200, message = "Mật khẩu của bạn đã được thay đổi thành công!", data = true });
        }
    }
}
