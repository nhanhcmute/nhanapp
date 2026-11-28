using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ECommerceAI.Models.Order;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Services.Implementations
{
    // Cấu hình MoMo, đọc từ section "MoMo" (hoặc biến môi trường MoMo__PartnerCode, MoMo__SecretKey...).
    // Giá trị mặc định là bộ khóa TEST công khai trong tài liệu/code mẫu của MoMo, chỉ chạy trên test-payment.momo.vn.
    // Khi có tài khoản riêng thì đặt lại trong backend/.env, không ghi vào code.
    public class MoMoOptions
    {
        public string PartnerCode { get; set; } = "MOMO";
        public string AccessKey { get; set; } = "F8BBA842ECF85";
        public string SecretKey { get; set; } = "K951B6PE1waDMi640xX08PD3vg6EkVlz";
        public string Endpoint { get; set; } = "https://test-payment.momo.vn/v2/gateway/api/create";
        // payWithMethod: trang MoMo cho chọn ví / thẻ ATM / thẻ quốc tế (test được trên web, không bắt buộc app)
        // captureWallet: chỉ thanh toán bằng ví (phải quét QR bằng app MoMo Test)
        public string RequestType { get; set; } = "payWithMethod";
        // Trang kết quả của frontend; frontend có thể gửi redirectUrl riêng (VD: domain Netlify)
        public string RedirectUrl { get; set; } = "http://localhost:3000/payment/result";
        // URL public của backend để MoMo gọi IPN. Để trống thì dùng ApiDomain + /api/payments/momo/ipn
        public string? IpnUrl { get; set; }
    }

    public class MoMoService : IMoMoService
    {
        private const char OrderIdSeparator = '_';

        private readonly HttpClient _httpClient;
        private readonly MoMoOptions _options;
        private readonly IConfiguration _configuration;
        private readonly ILogger<MoMoService> _logger;

        public MoMoService(HttpClient httpClient, IConfiguration configuration, ILogger<MoMoService> logger)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
            _options = new MoMoOptions();
            configuration.GetSection("MoMo").Bind(_options);

            // Biến môi trường để trống (VD: "MoMo__SecretKey=" trong .env) sẽ ghi đè thành chuỗi rỗng, nên lấy lại mặc định
            var defaults = new MoMoOptions();
            if (string.IsNullOrWhiteSpace(_options.PartnerCode)) _options.PartnerCode = defaults.PartnerCode;
            if (string.IsNullOrWhiteSpace(_options.AccessKey)) _options.AccessKey = defaults.AccessKey;
            if (string.IsNullOrWhiteSpace(_options.SecretKey)) _options.SecretKey = defaults.SecretKey;
            if (string.IsNullOrWhiteSpace(_options.Endpoint)) _options.Endpoint = defaults.Endpoint;
            if (string.IsNullOrWhiteSpace(_options.RequestType)) _options.RequestType = defaults.RequestType;
            if (string.IsNullOrWhiteSpace(_options.RedirectUrl)) _options.RedirectUrl = defaults.RedirectUrl;
        }

        public long ToMoMoAmount(decimal amount) => (long)Math.Round(amount, MidpointRounding.AwayFromZero);

        public string? ExtractOrderCode(string? moMoOrderId)
        {
            if (string.IsNullOrEmpty(moMoOrderId)) return null;
            var index = moMoOrderId.LastIndexOf(OrderIdSeparator);
            return index > 0 ? moMoOrderId[..index] : moMoOrderId;
        }

        private string GetIpnUrl()
        {
            if (!string.IsNullOrWhiteSpace(_options.IpnUrl)) return _options.IpnUrl!;
            var apiDomain = (_configuration["ApiDomain"] ?? "http://localhost:5000").TrimEnd('/');
            return $"{apiDomain}/api/payments/momo/ipn";
        }

        private string Sign(string rawData)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_options.SecretKey));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(rawData));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        public async Task<MoMoCreateResult> CreatePaymentAsync(order_model order, string? redirectUrl)
        {
            var amount = ToMoMoAmount(order.TotalAmount);
            // Giới hạn số tiền của MoMo: 1.000đ - 50.000.000đ
            if (amount < 1000 || amount > 50_000_000)
            {
                return new MoMoCreateResult
                {
                    Success = false,
                    Message = "MoMo chỉ hỗ trợ đơn từ 1.000đ đến 50.000.000đ"
                };
            }

            // MoMo không cho dùng lại orderId, nên mỗi lần bấm thanh toán thêm hậu tố thời gian
            var moMoOrderId = $"{order.OrderCode}{OrderIdSeparator}{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
            var requestId = Guid.NewGuid().ToString("N");
            var orderInfo = $"Thanh toan don hang {order.OrderCode}";
            var finalRedirectUrl = string.IsNullOrWhiteSpace(redirectUrl) ? _options.RedirectUrl : redirectUrl!;
            var ipnUrl = GetIpnUrl();
            const string extraData = "";

            // Chuỗi ký: các key xếp theo a-z, theo tài liệu MoMo
            var rawSignature =
                $"accessKey={_options.AccessKey}" +
                $"&amount={amount}" +
                $"&extraData={extraData}" +
                $"&ipnUrl={ipnUrl}" +
                $"&orderId={moMoOrderId}" +
                $"&orderInfo={orderInfo}" +
                $"&partnerCode={_options.PartnerCode}" +
                $"&redirectUrl={finalRedirectUrl}" +
                $"&requestId={requestId}" +
                $"&requestType={_options.RequestType}";

            var body = new
            {
                partnerCode = _options.PartnerCode,
                partnerName = "Nhan's Pet Haven",
                storeId = "PetHaven",
                requestId,
                amount,
                orderId = moMoOrderId,
                orderInfo,
                redirectUrl = finalRedirectUrl,
                ipnUrl,
                lang = "vi",
                requestType = _options.RequestType,
                autoCapture = true,
                extraData,
                signature = Sign(rawSignature)
            };

            var rawRequest = JsonSerializer.Serialize(body);
            var result = new MoMoCreateResult
            {
                MoMoOrderId = moMoOrderId,
                RequestId = requestId,
                Amount = amount,
                RawRequest = rawRequest
            };

            try
            {
                using var content = new StringContent(rawRequest, Encoding.UTF8, "application/json");
                using var response = await _httpClient.PostAsync(_options.Endpoint, content);
                var responseText = await response.Content.ReadAsStringAsync();
                result.RawResponse = responseText;

                using var doc = JsonDocument.Parse(responseText);
                var root = doc.RootElement;
                var resultCode = root.TryGetProperty("resultCode", out var rc) && rc.ValueKind == JsonValueKind.Number ? rc.GetInt32() : -1;
                var message = root.TryGetProperty("message", out var msg) ? msg.GetString() : null;

                if (resultCode == 0 && root.TryGetProperty("payUrl", out var payUrl) && !string.IsNullOrEmpty(payUrl.GetString()))
                {
                    result.Success = true;
                    result.PayUrl = payUrl.GetString();
                    result.Message = "Tạo link thanh toán MoMo thành công";
                }
                else
                {
                    _logger.LogWarning("MoMo create failed for {OrderCode}: {Response}", order.OrderCode, responseText);
                    result.Message = $"MoMo từ chối tạo thanh toán: {message ?? "không rõ lỗi"} (mã {resultCode})";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error calling MoMo create API for {OrderCode}", order.OrderCode);
                result.Message = "Không kết nối được tới MoMo, vui lòng thử lại";
            }

            return result;
        }

        public bool VerifyResultSignature(IDictionary<string, string> fields)
        {
            string Get(string key) => fields.TryGetValue(key, out var value) ? value ?? string.Empty : string.Empty;

            var signature = Get("signature");
            if (string.IsNullOrEmpty(signature)) return false;

            // Các field MoMo ký khi trả kết quả (IPN và redirectUrl), xếp a-z. accessKey không có trong
            // dữ liệu trả về nên lấy từ cấu hình của mình.
            var rawSignature =
                $"accessKey={_options.AccessKey}" +
                $"&amount={Get("amount")}" +
                $"&extraData={Get("extraData")}" +
                $"&message={Get("message")}" +
                $"&orderId={Get("orderId")}" +
                $"&orderInfo={Get("orderInfo")}" +
                $"&orderType={Get("orderType")}" +
                $"&partnerCode={Get("partnerCode")}" +
                $"&payType={Get("payType")}" +
                $"&requestId={Get("requestId")}" +
                $"&responseTime={Get("responseTime")}" +
                $"&resultCode={Get("resultCode")}" +
                $"&transId={Get("transId")}";

            var expected = Sign(rawSignature);
            // So sánh thời gian hằng để không lộ chữ ký qua thời gian phản hồi
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expected),
                Encoding.UTF8.GetBytes(signature.ToLowerInvariant()));
        }
    }
}
