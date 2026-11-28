using System.Security.Claims;
using System.Text.Json;
using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace backend.Tests.Support
{
    /// <summary>Kết quả API đọc về dạng JSON để kiểm tra status / code / data</summary>
    public record ApiResult(int Status, JsonElement Body)
    {
        public JsonElement Data => Body.GetProperty("data");

        public string? Code => Body.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    public static class TestHelpers
    {
        private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

        public static ClaimsPrincipal Anonymous() => new(new ClaimsIdentity());

        public static ClaimsPrincipal User(string id, string role = Roles.Customer) => new(new ClaimsIdentity(
            new[] { new Claim("sub", id), new Claim("name", id), new Claim("role", role) }, "test", "name", "role"));

        public static T As<T>(this T controller, ClaimsPrincipal user) where T : ControllerBase
        {
            controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } };
            return controller;
        }

        public static async Task<ApiResult> Read(this Task<IActionResult> action)
        {
            var result = Assert.IsAssignableFrom<ObjectResult>(await action);
            return new ApiResult(result.StatusCode ?? 200, JsonSerializer.SerializeToElement(result.Value, Web));
        }
    }
}
