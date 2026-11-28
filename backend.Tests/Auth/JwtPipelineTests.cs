using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using ECommerceAI.Models.User;
using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace backend.Tests.Auth
{
    // Chạy đúng cấu hình JWT của ứng dụng trên server giả, không cần database
    public class JwtPipelineTests : IAsyncLifetime
    {
        private const string Secret = "unit-test-secret-0123456789-abcdefghij";

        private WebApplication _app = null!;
        private HttpClient _client = null!;
        private JwtTokenService _tokens = null!;

        public async Task InitializeAsync()
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Secret"] = Secret });
            builder.AddJwtAuth();

            _app = builder.Build();
            _app.UseAuthentication();
            _app.RejectInvalidTokens();
            _app.UseAuthorization();
            _app.MapGet("/public", () => "ok");
            _app.MapGet("/me", (HttpContext c) => c.User.UserId()).RequireAuthorization();
            _app.MapGet("/admin", () => "ok").RequireAuthorization(p => p.RequireRole(Roles.Admin));
            await _app.StartAsync();

            _client = _app.GetTestClient();
            _tokens = _app.Services.GetRequiredService<JwtTokenService>();
        }

        public async Task DisposeAsync() => await _app.DisposeAsync();

        private string TokenFor(int role) => _tokens.Create(new user_model { Id = "u1", Username = "alice", Role = role }).Token;

        private static string Custom(string secret = Secret, string issuer = "petshop-api", string audience = "petshop-web", int minutes = 30)
        {
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
            var token = new JwtSecurityToken(issuer, audience,
                new[] { new Claim("sub", "u1"), new Claim("role", Roles.Admin) },
                notBefore: DateTime.UtcNow.AddHours(-2), expires: DateTime.UtcNow.AddMinutes(minutes),
                signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        private async Task<HttpResponseMessage> Get(string path, string? token = null)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, path);
            if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return await _client.SendAsync(request);
        }

        [Fact]
        public void Token_carries_id_role_and_expires_after_8_hours()
        {
            var (token, expiresAt) = _tokens.Create(new user_model { Id = "u1", Username = "alice", Role = 2 });
            var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token);

            Assert.Equal("u1", parsed.Claims.Single(c => c.Type == "sub").Value);
            Assert.Equal(Roles.Customer, parsed.Claims.Single(c => c.Type == "role").Value);
            Assert.InRange(expiresAt, DateTime.UtcNow.AddHours(7.9), DateTime.UtcNow.AddHours(8.1));
            Assert.DoesNotContain(parsed.Claims, c => c.Type.Contains("password", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task Valid_token_identifies_the_user()
        {
            var response = await Get("/me", TokenFor(2));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("u1", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Missing_token_gets_401_with_api_error_body()
        {
            var response = await Get("/me");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Contains("\"status\":401", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Role_is_enforced()
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Get("/admin", TokenFor(2))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Get("/admin", TokenFor(1))).StatusCode);
        }

        public static IEnumerable<object[]> BadTokens()
        {
            yield return new object[] { "garbage" };
            yield return new object[] { Custom(secret: "another-secret-another-secret-another") };
            yield return new object[] { Custom(minutes: -5) };
            yield return new object[] { Custom(issuer: "someone-else") };
            yield return new object[] { Custom(audience: "someone-else") };
            // alg = none, không chữ ký
            var parts = Custom().Split('.');
            yield return new object[] { $"{Base64UrlEncoder.Encode("{\"alg\":\"none\"}")}.{parts[1]}." };
            // sửa nội dung nhưng giữ chữ ký cũ
            var other = Custom(minutes: 600).Split('.');
            yield return new object[] { $"{parts[0]}.{other[1]}.{parts[2]}" };
        }

        [Theory]
        [MemberData(nameof(BadTokens))]
        public async Task Invalid_token_is_rejected_even_on_public_endpoints(string token)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/me", token)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/public", token)).StatusCode);
        }

        [Fact]
        public async Task Public_endpoint_works_without_token()
        {
            Assert.Equal(HttpStatusCode.OK, (await Get("/public")).StatusCode);
        }

        [Theory]
        [InlineData("")]
        [InlineData("too-short")]
        public void App_refuses_to_start_without_a_strong_secret(string secret)
        {
            var builder = WebApplication.CreateBuilder();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Secret"] = secret });

            Assert.Throws<InvalidOperationException>(() => builder.AddJwtAuth());
        }
    }
}
