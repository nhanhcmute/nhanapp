using System.Text.Json;
using backend.Tests.Support;
using ECommerceAI.Controllers;
using ECommerceAI.Models.User;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Auth;
using ECommerceAI.Services.Implementations;
using ECommerceAI.Services.Interfaces;
using ECommerceAI.Models.Auth;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using static backend.Tests.Support.TestHelpers;

namespace backend.Tests.Controllers
{
    public class UserControllerTests
    {
        private readonly Mock<IUserRepo> _users = new();
        private readonly Mock<IEmailService> _email = new();
        private readonly MemoryCache _cache = new(new MemoryCacheOptions());
        private readonly user_controller _controller;
        private readonly user_model _alice = new() { Id = "alice-id", Username = "alice", Email = "alice@example.invalid", Password = "oldpass", Role = 2 };
        private string _sentOtp = string.Empty;

        public UserControllerTests()
        {
            _users.Setup(r => r.GetByUsernameAsync("alice")).ReturnsAsync(_alice);
            _users.Setup(r => r.GetByIdAsync("alice-id")).ReturnsAsync(_alice);
            _users.Setup(r => r.UpdatePasswordAsync(It.IsAny<string>(), It.IsAny<string>()))
                .Callback<string, string>((_, hash) => _alice.Password = hash)
                .ReturnsAsync(true);
            _users.Setup(r => r.CreateAsync(It.IsAny<user_model>()))
                .ReturnsAsync((user_model u) => { u.Id = "new-id"; return u; });
            _email.Setup(e => e.SendOTPEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .Callback<string, string, string>((_, code, _) => _sentOtp = code)
                .ReturnsAsync(true);

            var tokens = new JwtTokenService(new JwtOptions { Secret = "unit-test-secret-0123456789-abcdefghij" });
            _controller = new user_controller(
                _users.Object,
                new OTPCacheService(_cache, NullLogger<OTPCacheService>.Instance),
                Mock.Of<IAddressRepo>(),
                _email.Object,
                NullLogger<user_controller>.Instance,
                new ConfigurationBuilder().Build(),
                tokens,
                _cache).As(Anonymous());
        }

        private Task<ApiResult> Login(string password) =>
            _controller.login(new login_request { username = "alice", password = password }).Read();

        private async Task<ApiResult> VerifyOtp(string email, string type, string? code = null)
        {
            return await _controller.verify_otp(new verify_otp_request { email = email, otpCode = code ?? _sentOtp, type = type }).Read();
        }

        private Task<ApiResult> SendOtp(string email, string type, string? username = null) =>
            _controller.send_otp(new send_otp_request { email = email, type = type, username = username! }).Read();

        private Task<ApiResult> Signup(string email) =>
            _controller.signup(new signup_request { name = "New", email = email, username = "newbie", password = "NewPass!123", role = 1 }).Read();

        private Task<ApiResult> Reset(string token) =>
            _controller.reset_password(new reset_password_request { username = "alice", new_password = "Changed!123", reset_token = token }).Read();

        [Fact]
        public async Task Login_returns_a_token_and_never_the_password()
        {
            var result = await Login("oldpass");

            Assert.Equal(200, result.Status);
            Assert.NotEmpty(result.Data.GetProperty("token").GetString()!);
            Assert.False(result.Data.TryGetProperty("password", out _));
        }

        [Fact]
        public async Task Login_upgrades_a_plaintext_password_to_a_hash()
        {
            await Login("oldpass");

            Assert.StartsWith("v1:", _alice.Password);
            Assert.Equal(200, (await Login("oldpass")).Status);
            _users.Verify(r => r.UpdatePasswordAsync("alice", It.IsAny<string>()), Times.Once);
        }

        [Fact]
        public async Task Wrong_password_is_rejected_and_nothing_changes()
        {
            var result = await Login("nope");

            Assert.Equal(401, result.Status);
            Assert.Equal("oldpass", _alice.Password);
        }

        [Fact]
        public async Task Signup_requires_a_verified_email()
        {
            var result = await Signup("new@example.invalid");

            Assert.Equal(400, result.Status);
            _users.Verify(r => r.CreateAsync(It.IsAny<user_model>()), Times.Never);
        }

        [Fact]
        public async Task Signup_after_otp_stores_a_hash_and_ignores_requested_role()
        {
            await SendOtp("new@example.invalid", "signup");
            await VerifyOtp("new@example.invalid", "signup");

            var result = await Signup("new@example.invalid");

            Assert.Equal(200, result.Status);
            _users.Verify(r => r.CreateAsync(It.Is<user_model>(u => u.Role == 2 && u.Password.StartsWith("v1:"))), Times.Once);
            // Mỗi lần xác thực chỉ đăng ký được một lần
            Assert.Equal(400, (await Signup("new@example.invalid")).Status);
        }

        [Theory]
        [InlineData("")]
        [InlineData("guessed-token")]
        public async Task Password_cannot_be_reset_without_the_otp_token(string token)
        {
            var result = await Reset(token);

            Assert.Equal(403, result.Status);
            Assert.Equal("oldpass", _alice.Password);
        }

        [Fact]
        public async Task Password_reset_works_once_after_otp()
        {
            await SendOtp(_alice.Email, "forgot_password", "alice");
            var token = (await VerifyOtp(_alice.Email, "forgot_password")).Data.GetProperty("resetToken").GetString()!;

            Assert.Equal(200, (await Reset(token)).Status);
            Assert.True(PasswordService.Verify(_alice.Password, "Changed!123", out _));
            Assert.Equal(403, (await Reset(token)).Status);
        }

        [Fact]
        public async Task Reset_token_of_another_email_cannot_be_used()
        {
            _cache.Set("reset_password_stolen", "mallory@example.invalid");

            Assert.Equal(403, (await Reset("stolen")).Status);
        }

        [Fact]
        public async Task Otp_is_cancelled_after_five_wrong_attempts()
        {
            await SendOtp("new@example.invalid", "signup");
            var wrong = _sentOtp == "111111" ? "222222" : "111111";
            for (var i = 0; i < 5; i++) await VerifyOtp("new@example.invalid", "signup", wrong);

            Assert.Equal(400, (await VerifyOtp("new@example.invalid", "signup")).Status);
        }

        [Fact]
        public async Task Change_password_checks_the_old_one()
        {
            _controller.As(User("alice-id"));

            var wrong = await _controller.change_password(new change_password_request { old_password = "bad", new_password = "Changed!123" }).Read();
            var weak = await _controller.change_password(new change_password_request { old_password = "oldpass", new_password = "short" }).Read();
            var ok = await _controller.change_password(new change_password_request { old_password = "oldpass", new_password = "Changed!123" }).Read();

            Assert.Equal("wrong_password", wrong.Code);
            Assert.Equal("weak_password", weak.Code);
            Assert.Equal(200, ok.Status);
            Assert.True(PasswordService.Verify(_alice.Password, "Changed!123", out _));
        }

        [Fact]
        public async Task Customer_asking_for_another_user_only_gets_themself()
        {
            _users.Setup(r => r.FindByIdAsync("alice-id", It.IsAny<CancellationToken>())).ReturnsAsync(_alice);
            _controller.As(User("alice-id"));
            var body = JsonSerializer.SerializeToElement(new { id = "bob-id" });

            var result = await _controller.getUserLogin(body, default).Read();

            Assert.Equal("alice-id", result.Data.GetProperty("id").GetString());
            Assert.Equal(string.Empty, result.Data.GetProperty("password").GetString());
        }
    }
}
