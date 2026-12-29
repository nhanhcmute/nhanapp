using System.Security.Cryptography;
using System.Text;
using ECommerceAI.Services.Implementations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace backend.Tests.Services
{
    public class MoMoServiceTests
    {
        private static MoMoService Service() => new(
            new HttpClient(),
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MoMo:AccessKey"] = "access", ["MoMo:SecretKey"] = "test-secret",
            }).Build(),
            NullLogger<MoMoService>.Instance);

        private static Dictionary<string, string> SignedResult()
        {
            var keys = new[] { "amount", "extraData", "message", "orderId", "orderInfo", "orderType", "partnerCode",
                "payType", "requestId", "responseTime", "resultCode", "transId" };
            var fields = keys.ToDictionary(k => k, k => k == "amount" ? "120000" : "v");
            var raw = "accessKey=access&" + string.Join("&", keys.Select(k => $"{k}={fields[k]}"));
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes("test-secret"));
            fields["signature"] = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
            return fields;
        }

        [Fact]
        public void Correct_signature_is_accepted() => Assert.True(Service().VerifyResultSignature(SignedResult()));

        [Fact]
        public void Tampered_amount_is_rejected()
        {
            var fields = SignedResult();
            fields["amount"] = "1000";

            Assert.False(Service().VerifyResultSignature(fields));
        }

        [Fact]
        public void Missing_signature_is_rejected()
        {
            var fields = SignedResult();
            fields.Remove("signature");

            Assert.False(Service().VerifyResultSignature(fields));
        }

        [Theory]
        [InlineData("DH1_1700000000", "DH1")]
        [InlineData("DH1", "DH1")]
        [InlineData("", null)]
        public void Order_code_is_taken_from_the_momo_order_id(string id, string? expected) =>
            Assert.Equal(expected, Service().ExtractOrderCode(id));

        [Theory]
        [InlineData(1000.5, 1001)]
        [InlineData(20000, 20000)]
        public void Amount_is_rounded_to_whole_dong(double amount, long expected) =>
            Assert.Equal(expected, Service().ToMoMoAmount((decimal)amount));
    }
}
