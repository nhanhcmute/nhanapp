using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.DTOs.Payment;
using ECommerceAI.Models.Payment;
using ECommerceAI.Models.Order;
using ECommerceAI.Models.Product;
using ECommerceAI.Services.Interfaces;
using System.Text.Json;

namespace ECommerceAI.Controllers
{
    [ApiController]
    [Route("api/payments")]
    public class PaymentController : ControllerBase
    {
        private readonly IPaymentRepo _paymentRepo;
        private readonly IOrderRepo _orderRepo;
        private readonly IInventoryRepo _inventoryRepo;
        private readonly IOrderWorkflowService _workflow;
        private readonly IMoMoService _moMoService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<PaymentController> _logger;

        public PaymentController(
            IPaymentRepo paymentRepo,
            IOrderRepo orderRepo,
            IInventoryRepo inventoryRepo,
            IOrderWorkflowService workflow,
            IMoMoService moMoService,
            IConfiguration configuration,
            ILogger<PaymentController> logger)
        {
            _paymentRepo = paymentRepo;
            _orderRepo = orderRepo;
            _inventoryRepo = inventoryRepo;
            _workflow = workflow;
            _moMoService = moMoService;
            _configuration = configuration;
            _logger = logger;
        }

        /// <summary>
        /// GET /api/payment-methods - Lấy danh sách phương thức thanh toán
        /// </summary>
        [HttpGet("payment-methods")]
        public async Task<IActionResult> GetPaymentMethods()
        {
            try
            {
                var methods = await _paymentRepo.GetActivePaymentMethodsAsync();
                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = methods
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting payment methods");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi lấy danh sách phương thức thanh toán",
                    data = (object?)null
                });
            }
        }

        // Chỉ nhận redirectUrl thuộc domain frontend được phép, tránh bị lợi dụng để chuyển khách sang trang lạ
        private string? GetSafeRedirectUrl(string? redirectUrl)
        {
            if (string.IsNullOrWhiteSpace(redirectUrl) ||
                !Uri.TryCreate(redirectUrl, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                return null;
            }

            var allowedOrigins = _configuration.GetSection("AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
            if (allowedOrigins.Length == 0) return redirectUrl;

            var origin = uri.GetLeftPart(UriPartial.Authority);
            return allowedOrigins.Any(o => string.Equals(o.TrimEnd('/'), origin, StringComparison.OrdinalIgnoreCase))
                ? redirectUrl
                : null;
        }

        /// <summary>
        /// POST /api/payments/init - Khởi tạo thanh toán online, trả về link để chuyển khách sang cổng thanh toán
        /// </summary>
        [HttpPost("init")]
        public async Task<IActionResult> InitPayment([FromBody] InitPaymentRequest request)
        {
            try
            {
                var order = await _orderRepo.GetByIdAsync(request.OrderId);
                if (order == null)
                {
                    return NotFound(new
                    {
                        status = 404,
                        message = "Không tìm thấy đơn hàng",
                        data = (object?)null
                    });
                }

                if (!User.CanAccess(order.CustomerId))
                {
                    return StatusCode(User.UserId() == null ? 401 : 403, new
                    {
                        status = User.UserId() == null ? 401 : 403,
                        message = "Bạn không có quyền truy cập đơn hàng này",
                        data = (object?)null
                    });
                }

                // Cho thanh toán lại khi lần trước thất bại / khách hủy trên trang MoMo
                if (order.Status != OrderStatus.PENDING_PAYMENT && order.Status != OrderStatus.PAYMENT_FAILED)
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Đơn hàng không ở trạng thái chờ thanh toán",
                        data = (object?)null
                    });
                }

                var method = (string.IsNullOrWhiteSpace(request.PaymentMethod) ? order.PaymentMethod : request.PaymentMethod)
                    .Trim().ToUpper();

                // Bảng payment_methods có thể chưa có dữ liệu: chỉ chặn khi admin đã cấu hình và tắt phương thức này
                var paymentMethod = await _paymentRepo.GetPaymentMethodByCodeAsync(method);
                if (paymentMethod != null && !paymentMethod.IsActive)
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Phương thức thanh toán đã bị vô hiệu hóa",
                        data = (object?)null
                    });
                }

                if (method != "MOMO")
                {
                    // VNPAY / PAYPAL chưa có tài khoản sandbox nên chưa tích hợp
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Hiện chỉ hỗ trợ thanh toán online qua MoMo",
                        data = (object?)null
                    });
                }

                var moMo = await _moMoService.CreatePaymentAsync(order, GetSafeRedirectUrl(request.RedirectUrl));
                if (!moMo.Success)
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = moMo.Message,
                        data = (object?)null
                    });
                }

                // Mỗi đơn chỉ giữ 1 payment record (webhook đọc payment đầu tiên của đơn), thanh toán lại thì cập nhật
                var payment = await _paymentRepo.GetByOrderIdAsync(order.Id);
                if (payment == null)
                {
                    payment = await _paymentRepo.CreateAsync(new payment_model
                    {
                        OrderId = order.Id,
                        Provider = "MOMO",
                        Status = PaymentTransactionStatus.PENDING,
                        Amount = moMo.Amount,
                        Currency = "VND",
                        PaymentUrl = moMo.PayUrl,
                        RawRequest = moMo.RawRequest,
                        RawResponse = moMo.RawResponse
                    });
                }
                else
                {
                    payment.Provider = "MOMO";
                    payment.Status = PaymentTransactionStatus.PENDING;
                    payment.Amount = moMo.Amount;
                    payment.PaymentUrl = moMo.PayUrl;
                    payment.RawRequest = moMo.RawRequest;
                    payment.RawResponse = moMo.RawResponse;
                    payment.UpdatedAt = DateTime.UtcNow;
                    payment = await _paymentRepo.UpdateAsync(payment.Id, payment);
                }

                // Khách đổi sang MoMo khi thanh toán lại thì cập nhật đơn cho khớp
                if (order.PaymentMethod != "MOMO")
                {
                    order.PaymentMethod = "MOMO";
                    await _orderRepo.UpdateAsync(order.Id, order);
                }

                return Ok(new
                {
                    status = 200,
                    message = moMo.Message,
                    data = new PaymentResponse
                    {
                        PaymentId = payment.Id,
                        OrderId = order.Id,
                        OrderCode = order.OrderCode,
                        PaymentUrl = moMo.PayUrl ?? string.Empty,
                        Status = payment.Status.ToString(),
                        Amount = payment.Amount
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing payment");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi khởi tạo thanh toán",
                    data = (object?)null
                });
            }
        }

        // Kết quả xử lý dữ liệu MoMo trả về (dùng chung cho IPN và trang redirect)
        private record MoMoProcessResult(int StatusCode, string Message, order_model? Order, bool Paid);

        private async Task<MoMoProcessResult> ProcessMoMoResultAsync(IDictionary<string, string> fields, string source)
        {
            if (!_moMoService.VerifyResultSignature(fields))
            {
                _logger.LogWarning("MoMo {Source}: invalid signature {Data}", source, JsonSerializer.Serialize(fields));
                return new MoMoProcessResult(400, "Chữ ký MoMo không hợp lệ", null, false);
            }

            fields.TryGetValue("orderId", out var moMoOrderId);
            var orderCode = _moMoService.ExtractOrderCode(moMoOrderId);
            var order = string.IsNullOrEmpty(orderCode) ? null : await _orderRepo.GetByOrderCodeAsync(orderCode);
            if (order == null)
            {
                return new MoMoProcessResult(404, "Không tìm thấy đơn hàng", null, false);
            }

            fields.TryGetValue("resultCode", out var resultCode);
            fields.TryGetValue("amount", out var amountText);
            fields.TryGetValue("transId", out var transId);
            fields.TryGetValue("message", out var moMoMessage);

            // Số tiền MoMo báo về phải khớp với đơn
            var amountMatches = long.TryParse(amountText, out var paidAmount) &&
                                paidAmount == _moMoService.ToMoMoAmount(order.TotalAmount);
            var success = resultCode == "0" && amountMatches;
            if (resultCode == "0" && !amountMatches)
            {
                _logger.LogWarning("MoMo amount mismatch for {OrderCode}: {Amount} != {Total}", order.OrderCode, amountText, order.TotalAmount);
            }

            // IPN và redirect có thể cùng đến, hoặc MoMo gửi lại IPN: đơn đã xử lý thì không làm lại
            if (order.Status != OrderStatus.PENDING_PAYMENT && order.Status != OrderStatus.PAYMENT_FAILED)
            {
                var alreadyPaid = order.PaymentStatus == PaymentStatus.PAID || order.PaymentStatus == PaymentStatus.REFUNDED;
                return new MoMoProcessResult(200, alreadyPaid ? "Đơn hàng đã được thanh toán" : "Đơn hàng đã được xử lý trước đó", order, alreadyPaid);
            }

            var payment = await _paymentRepo.GetByOrderIdAsync(order.Id);
            if (payment != null)
            {
                payment.RawResponse = JsonSerializer.Serialize(fields);
                if (!string.IsNullOrEmpty(transId)) payment.ProviderTransactionId = transId;
                payment.UpdatedAt = DateTime.UtcNow;
                await _paymentRepo.UpdateAsync(payment.Id, payment);
            }

            if (success)
            {
                // Trừ kho, payment SUCCESS, log + thông báo. Tiền đã vào nên không chặn khi thiếu hàng.
                var result = await _workflow.MarkPaidAsync(order, null, $"MoMo {source}: thanh toán thành công (transId {transId})", requireStock: false);
                return new MoMoProcessResult(result.Success ? 200 : result.StatusCode, result.Success ? "Thanh toán thành công" : result.Message, result.Order ?? order, result.Success);
            }

            // Thất bại / khách hủy: đánh dấu để khách có thể bấm thanh toán lại
            if (payment != null)
            {
                payment.Status = PaymentTransactionStatus.FAILED;
                payment.UpdatedAt = DateTime.UtcNow;
                await _paymentRepo.UpdateAsync(payment.Id, payment);
            }

            if (order.Status == OrderStatus.PENDING_PAYMENT)
            {
                var oldStatus = order.Status;
                order.Status = OrderStatus.PAYMENT_FAILED;
                order.PaymentStatus = PaymentStatus.FAILED;
                await _workflow.SaveWithLogAsync(order, oldStatus, null, $"MoMo {source}: {moMoMessage} (mã {resultCode})",
                    "Thanh toán chưa thành công",
                    $"Thanh toán MoMo cho đơn hàng #{order.OrderCode} chưa thành công. Bạn có thể thanh toán lại trong mục Đơn hàng.");
            }

            return new MoMoProcessResult(200, $"Thanh toán không thành công: {moMoMessage}", order, false);
        }

        // Chuyển body JSON của MoMo thành dictionary chuỗi (số giữ nguyên dạng text để ký đúng)
        private static Dictionary<string, string> ToStringFields(JsonElement body)
        {
            var fields = new Dictionary<string, string>();
            if (body.ValueKind != JsonValueKind.Object) return fields;
            foreach (var prop in body.EnumerateObject())
            {
                fields[prop.Name] = prop.Value.ValueKind switch
                {
                    JsonValueKind.String => prop.Value.GetString() ?? string.Empty,
                    JsonValueKind.Null => string.Empty,
                    _ => prop.Value.GetRawText()
                };
            }
            return fields;
        }

        /// <summary>
        /// POST /api/payments/momo/ipn - MoMo gọi server-to-server báo kết quả. Phải trả HTTP 204.
        /// Chạy ở localhost thì MoMo không gọi tới được, khi đó kết quả được xử lý qua /momo/return.
        /// </summary>
        [HttpPost("momo/ipn")]
        public async Task<IActionResult> MoMoIpn([FromBody] JsonElement body)
        {
            try
            {
                var result = await ProcessMoMoResultAsync(ToStringFields(body), "IPN");
                if (result.StatusCode == 400 || result.StatusCode == 404)
                {
                    return StatusCode(result.StatusCode, new { status = result.StatusCode, message = result.Message, data = (object?)null });
                }
                return NoContent();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing MoMo IPN");
                return StatusCode(500, new { status = 500, message = "Đã xảy ra lỗi khi xử lý IPN", data = (object?)null });
            }
        }

        /// <summary>
        /// POST /api/payments/momo/return - Trang /payment/result của frontend gửi các query MoMo trả về
        /// để backend kiểm tra chữ ký và cập nhật đơn (không tin kết quả hiển thị trên URL).
        /// </summary>
        [HttpPost("momo/return")]
        public async Task<IActionResult> MoMoReturn([FromBody] Dictionary<string, string> query)
        {
            try
            {
                var result = await ProcessMoMoResultAsync(query ?? new Dictionary<string, string>(), "redirect");
                return StatusCode(result.StatusCode, new
                {
                    status = result.StatusCode,
                    message = result.Message,
                    data = result.Order == null ? null : new
                    {
                        OrderId = result.Order.Id,
                        OrderCode = result.Order.OrderCode,
                        TotalAmount = result.Order.TotalAmount,
                        Paid = result.Paid,
                        OrderStatus = result.Order.Status.ToString()
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing MoMo return");
                return StatusCode(500, new { status = 500, message = "Đã xảy ra lỗi khi xử lý kết quả thanh toán", data = (object?)null });
            }
        }

        /// <summary>
        /// GET /api/payments/{paymentId}/status - Lấy trạng thái thanh toán
        /// </summary>
        [HttpGet("{paymentId}/status")]
        public async Task<IActionResult> GetPaymentStatus(string paymentId)
        {
            try
            {
                var payment = await _paymentRepo.GetByIdAsync(paymentId);
                if (payment == null)
                {
                    return NotFound(new
                    {
                        status = 404,
                        message = "Không tìm thấy giao dịch thanh toán",
                        data = (object?)null
                    });
                }

                var order = await _orderRepo.GetByIdAsync(payment.OrderId);
                if (order == null)
                {
                    return NotFound(new
                    {
                        status = 404,
                        message = "Không tìm thấy đơn hàng",
                        data = (object?)null
                    });
                }

                if (!User.CanAccess(order.CustomerId))
                {
                    return StatusCode(User.UserId() == null ? 401 : 403, new
                    {
                        status = User.UserId() == null ? 401 : 403,
                        message = "Bạn không có quyền truy cập đơn hàng này",
                        data = (object?)null
                    });
                }

                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = new PaymentStatusResponse
                    {
                        PaymentId = payment.Id,
                        OrderId = order.Id,
                        OrderCode = order.OrderCode,
                        Status = payment.Status.ToString(),
                        PaymentStatus = order.PaymentStatus.ToString(),
                        Amount = payment.Amount
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting payment status");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi lấy trạng thái thanh toán",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// POST /api/payments/webhook/{provider} - Webhook từ cổng thanh toán
        /// </summary>
        [Authorize(Roles = Roles.Admin)]
        [HttpPost("webhook/{provider}")]
        public async Task<IActionResult> Webhook(string provider, [FromBody] Dictionary<string, object> webhookData)
        {
            try
            {
                _logger.LogInformation($"Received webhook from {provider}: {JsonSerializer.Serialize(webhookData)}");

                // MoMo đã có endpoint riêng kiểm tra chữ ký; không nhận MoMo ở webhook chung (chưa kiểm tra chữ ký)
                if (provider.Equals("MOMO", StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "MoMo dùng endpoint /api/payments/momo/ipn",
                        data = (object?)null
                    });
                }

                // TODO: Validate signature theo từng provider
                // Hiện tại chỉ xử lý cơ bản

                string? orderCode = null;
                string? transactionId = null;
                string? status = null;
                decimal? amount = null;

                // Parse webhook data theo từng provider
                if (provider.ToUpper() == "VNPAY")
                {
                    orderCode = webhookData.GetValueOrDefault("vnp_TxnRef")?.ToString();
                    transactionId = webhookData.GetValueOrDefault("vnp_TransactionNo")?.ToString();
                    var responseCode = webhookData.GetValueOrDefault("vnp_ResponseCode")?.ToString();
                    status = responseCode == "00" ? "SUCCESS" : "FAILED";
                    var amountStr = webhookData.GetValueOrDefault("vnp_Amount")?.ToString();
                    if (!string.IsNullOrEmpty(amountStr) && decimal.TryParse(amountStr, out var parsedAmount))
                    {
                        amount = parsedAmount / 100; // VNPAY trả về số tiền * 100
                    }
                }
                else if (provider.ToUpper() == "MOMO")
                {
                    orderCode = webhookData.GetValueOrDefault("orderId")?.ToString();
                    transactionId = webhookData.GetValueOrDefault("transId")?.ToString();
                    var resultCode = webhookData.GetValueOrDefault("resultCode")?.ToString();
                    status = resultCode == "0" ? "SUCCESS" : "FAILED";
                    var amountStr = webhookData.GetValueOrDefault("amount")?.ToString();
                    if (!string.IsNullOrEmpty(amountStr) && decimal.TryParse(amountStr, out var parsedAmount))
                    {
                        amount = parsedAmount;
                    }
                }
                else if (provider.ToUpper() == "PAYPAL")
                {
                    orderCode = webhookData.GetValueOrDefault("order_id")?.ToString();
                    transactionId = webhookData.GetValueOrDefault("transaction_id")?.ToString();
                    status = webhookData.GetValueOrDefault("status")?.ToString()?.ToUpper();
                    var amountStr = webhookData.GetValueOrDefault("amount")?.ToString();
                    if (!string.IsNullOrEmpty(amountStr) && decimal.TryParse(amountStr, out var parsedAmount))
                    {
                        amount = parsedAmount;
                    }
                }

                if (string.IsNullOrEmpty(orderCode))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Không tìm thấy orderCode trong webhook data",
                        data = (object?)null
                    });
                }

                var order = await _orderRepo.GetByOrderCodeAsync(orderCode);
                if (order == null)
                {
                    return NotFound(new
                    {
                        status = 404,
                        message = "Không tìm thấy đơn hàng",
                        data = (object?)null
                    });
                }

                var payment = await _paymentRepo.GetByOrderIdAsync(order.Id);
                if (payment == null)
                {
                    return NotFound(new
                    {
                        status = 404,
                        message = "Không tìm thấy giao dịch thanh toán",
                        data = (object?)null
                    });
                }

                // Cập nhật payment
                payment.RawResponse = JsonSerializer.Serialize(webhookData);
                if (!string.IsNullOrEmpty(transactionId))
                {
                    payment.ProviderTransactionId = transactionId;
                }

                // Webhook có thể bị gửi lại nhiều lần: chỉ xử lý khi đơn còn đang chờ thanh toán,
                // nếu không đơn đã hủy / đã giao có thể bị đổi trạng thái và kho bị trừ thêm lần nữa
                if (order.Status != OrderStatus.PENDING_PAYMENT && order.Status != OrderStatus.PAYMENT_FAILED)
                {
                    await _paymentRepo.UpdateAsync(payment.Id, payment);
                    return Ok(new
                    {
                        status = 200,
                        message = "Đơn hàng đã được xử lý trước đó",
                        data = new { OrderId = order.Id, PaymentStatus = payment.Status.ToString() }
                    });
                }

                // Số tiền cổng thanh toán báo về phải khớp tổng tiền đơn
                if (status == "SUCCESS" && amount.HasValue && amount.Value != order.TotalAmount)
                {
                    _logger.LogWarning("Webhook amount mismatch for order {OrderCode}: {Amount} != {Total}", order.OrderCode, amount, order.TotalAmount);
                    status = "FAILED";
                }

                if (status == "SUCCESS")
                {
                    await _paymentRepo.UpdateAsync(payment.Id, payment);
                    // MarkPaid: trừ kho, payment SUCCESS, log + thông báo. Tiền đã vào nên không chặn khi thiếu hàng.
                    var result = await _workflow.MarkPaidAsync(order, null, $"Webhook từ {provider}: SUCCESS", requireStock: false);
                    if (!result.Success)
                    {
                        return StatusCode(result.StatusCode, new { status = result.StatusCode, message = result.Message, data = (object?)null });
                    }
                    payment.Status = PaymentTransactionStatus.SUCCESS;
                }
                else if (order.Status == OrderStatus.PENDING_PAYMENT)
                {
                    payment.Status = PaymentTransactionStatus.FAILED;
                    payment.UpdatedAt = DateTime.UtcNow;
                    await _paymentRepo.UpdateAsync(payment.Id, payment);

                    var oldOrderStatus = order.Status;
                    order.PaymentStatus = PaymentStatus.FAILED;
                    order.Status = OrderStatus.PAYMENT_FAILED;
                    await _workflow.SaveWithLogAsync(order, oldOrderStatus, null, $"Webhook từ {provider}: {status}",
                        "Thanh toán thất bại",
                        $"Thanh toán cho đơn hàng #{order.OrderCode} không thành công. Vui lòng thử lại.");
                }

                return Ok(new
                {
                    status = 200,
                    message = "Webhook processed successfully",
                    data = new { OrderId = order.Id, PaymentStatus = payment.Status.ToString() }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error processing webhook from {provider}");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi xử lý webhook",
                    data = (object?)null
                });
            }
        }
    }
}

