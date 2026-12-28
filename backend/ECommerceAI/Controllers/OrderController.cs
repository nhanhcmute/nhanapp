using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.DTOs.Checkout;
using ECommerceAI.Models.Cart;
using ECommerceAI.Models.Order;
using ECommerceAI.Models.Coupon;
using ECommerceAI.Models.Product;
using ECommerceAI.Models.Common;
using ECommerceAI.Models.Shipping;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Controllers
{
    [ApiController]
    [Route("api/orders")]
    public class OrderController : ControllerBase
    {
        private static readonly HashSet<string> SupportedPaymentMethods = new(StringComparer.OrdinalIgnoreCase)
        {
            "COD", "VNPAY", "MOMO", "PAYPAL"
        };

        private readonly IOrderRepo _orderRepo;
        private readonly ICartRepo _cartRepo;
        private readonly IProductRepo _productRepo;
        private readonly IInventoryRepo _inventoryRepo;
        private readonly IShippingRepo _shippingRepo;
        private readonly ICouponRepo _couponRepo;
        private readonly INotificationService _notificationService;
        private readonly IOrderWorkflowService _workflow;
        private readonly ILogger<OrderController> _logger;

        public OrderController(
            IOrderRepo orderRepo,
            ICartRepo cartRepo,
            IProductRepo productRepo,
            IInventoryRepo inventoryRepo,
            IShippingRepo shippingRepo,
            ICouponRepo couponRepo,
            INotificationService notificationService,
            IOrderWorkflowService workflow,
            ILogger<OrderController> logger)
        {
            _orderRepo = orderRepo;
            _cartRepo = cartRepo;
            _productRepo = productRepo;
            _inventoryRepo = inventoryRepo;
            _shippingRepo = shippingRepo;
            _couponRepo = couponRepo;
            _notificationService = notificationService;
            _workflow = workflow;
            _logger = logger;
        }

        private IActionResult Denied() => User.UserId() == null
            ? Unauthorized(new { status = 401, message = "Vui lòng đăng nhập", data = (object?)null })
            : StatusCode(403, new { status = 403, message = "Bạn không có quyền truy cập đơn hàng này", data = (object?)null });

        private IActionResult Bad(string message) => BadRequest(new
        {
            status = 400,
            message,
            data = (object?)null
        });

        /// <summary>
        /// Tính giảm giá theo coupon trong Mongo. Trả về null nếu không áp dụng được.
        /// Dùng chung logic với CheckoutController.Preview.
        /// </summary>
        public static decimal? CalculateCouponDiscount(coupon_model? coupon, decimal subtotal)
        {
            if (coupon == null || coupon.Status != "active") return null;

            var now = DateTime.UtcNow;
            if (now < coupon.StartDate || now > coupon.EndDate) return null;
            if (subtotal < coupon.MinOrderAmount) return null;
            // Hết lượt sử dụng
            if (coupon.UsageLimit.HasValue && coupon.UsedCount >= coupon.UsageLimit.Value) return null;

            decimal discount;
            if (coupon.DiscountType == DiscountType.PERCENT)
            {
                discount = subtotal * (coupon.DiscountValue / 100);
                if (coupon.MaxDiscountAmount.HasValue && discount > coupon.MaxDiscountAmount.Value)
                {
                    discount = coupon.MaxDiscountAmount.Value;
                }
            }
            else
            {
                discount = coupon.DiscountValue;
            }

            // Giảm giá không được vượt quá tiền hàng (tránh tổng tiền âm)
            return Math.Clamp(discount, 0, subtotal);
        }

        private static readonly Dictionary<string, decimal> FallbackShippingFees = new(StringComparer.OrdinalIgnoreCase)
        {
            ["standard"] = 20000,
            ["express"] = 50000,
        };

        public const decimal FreeShippingThreshold = 500000;

        /// <summary>
        /// Phí ship phía server. Method trong DB (còn hoạt động) thì dùng BaseFee; không thì tra bảng giá theo mã
        /// "standard"/"express" (miễn phí khi tiền hàng đạt ngưỡng). Trả về null nếu không nhận ra phương thức.
        /// Dùng chung với CheckoutController.Preview.
        /// </summary>
        public static decimal? CalculateShippingFee(shipping_method_model? method, string? methodIdOrCode, decimal subtotal)
        {
            if (method != null && method.IsActive) return method.BaseFee;
            if (string.IsNullOrEmpty(methodIdOrCode)) return 0;
            if (!FallbackShippingFees.TryGetValue(methodIdOrCode, out var fee)) return null;
            return subtotal >= FreeShippingThreshold ? 0 : fee;
        }

        /// <summary>
        /// POST /api/orders - Tạo đơn hàng từ các sản phẩm được chọn trong giỏ
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CreateOrder([FromBody] CreateOrderRequest request, [FromQuery] string? customerId, [FromQuery] string? sessionId)
        {
            try
            {
                (customerId, sessionId) = User.Shopper(sessionId);
                if (string.IsNullOrEmpty(customerId) && string.IsNullOrEmpty(sessionId))
                {
                    return Bad("Thiếu customerId hoặc sessionId");
                }

                if (request == null) return Bad("Dữ liệu đặt hàng không hợp lệ");

                var paymentMethod = (request.PaymentMethod ?? string.Empty).Trim().ToUpper();
                if (!SupportedPaymentMethods.Contains(paymentMethod))
                {
                    return Bad("Phương thức thanh toán không hợp lệ");
                }

                var address = request.ShippingAddress;
                if (address == null ||
                    string.IsNullOrWhiteSpace(address.FullName) ||
                    string.IsNullOrWhiteSpace(address.Phone) ||
                    (string.IsNullOrWhiteSpace(address.AddressLine) && string.IsNullOrWhiteSpace(address.City)))
                {
                    return Bad("Vui lòng nhập đầy đủ họ tên, số điện thoại và địa chỉ giao hàng");
                }

                // Lấy cart
                var cart = await _cartRepo.FindActiveCartAsync(customerId, sessionId);
                if (cart == null) return Bad("Giỏ hàng trống");

                var allItems = (await _cartRepo.GetCartItemsAsync(cart.Id)).ToList();
                if (!allItems.Any()) return Bad("Giỏ hàng trống");

                // Trước đây luôn đặt cả giỏ dù khách chỉ tick vài món, rồi chuyển cả giỏ sang
                // converted_to_order -> các món không tick bị mất. Giờ chỉ lấy đúng món được chọn.
                var items = allItems;
                if (request.SelectedProductIds != null && request.SelectedProductIds.Count > 0)
                {
                    var selected = new HashSet<string>(request.SelectedProductIds);
                    items = allItems.Where(i => selected.Contains(i.ProductId)).ToList();
                }
                if (!items.Any()) return Bad("Không có sản phẩm nào được chọn để đặt hàng");

                // Batch load sản phẩm + biến thể (tránh N+1)
                var productsDict = await _productRepo.GetByIdsAsync(items.Select(i => i.ProductId).Distinct());
                var variantIds = items.Where(i => !string.IsNullOrEmpty(i.ProductVariantId))
                    .Select(i => i.ProductVariantId!).Distinct().ToList();
                var variantsDict = variantIds.Count > 0
                    ? await _inventoryRepo.GetVariantsByIdsAsync(variantIds)
                    : new Dictionary<string, product_variant_model>();

                // Kiểm tra sản phẩm còn bán và đủ hàng (kho thật sự bị trừ khi admin xác nhận / khách thanh toán)
                foreach (var item in items)
                {
                    if (!productsDict.TryGetValue(item.ProductId, out var product))
                    {
                        return Bad("Có sản phẩm trong giỏ không còn tồn tại, vui lòng xóa khỏi giỏ hàng");
                    }
                    if (product.Status == "Ngừng kinh doanh")
                    {
                        return Bad($"Sản phẩm \"{product.Name}\" đã ngừng kinh doanh");
                    }

                    int available;
                    if (!string.IsNullOrEmpty(item.ProductVariantId))
                    {
                        if (!variantsDict.TryGetValue(item.ProductVariantId, out var variant))
                        {
                            return Bad($"Biến thể của sản phẩm \"{product.Name}\" không còn tồn tại");
                        }
                        available = variant.StockQuantity;
                    }
                    else
                    {
                        available = product.Quantity;
                    }

                    if (item.Quantity > available)
                    {
                        return Bad(available <= 0
                            ? $"Sản phẩm \"{product.Name}\" đã hết hàng"
                            : $"Sản phẩm \"{product.Name}\" chỉ còn {available} sản phẩm trong kho");
                    }
                }

                // Tính toán giá
                decimal subtotal = items.Sum(i => i.Quantity * i.UnitPrice);

                // Phí ship do backend tự tính (DB hoặc bảng giá theo mã), không bao giờ lấy số client gửi lên
                var shippingMethod = string.IsNullOrEmpty(request.ShippingMethodId)
                    ? null
                    : await _shippingRepo.GetByIdAsync(request.ShippingMethodId);
                var computedFee = CalculateShippingFee(shippingMethod, request.ShippingMethodId, subtotal);
                if (computedFee == null) return Bad("Phương thức vận chuyển không hợp lệ");
                decimal shippingFee = computedFee.Value;

                // Giảm giá chỉ đến từ coupon trong Mongo; mã không tồn tại thì giảm 0
                decimal discountAmount = 0;
                coupon_model? coupon = null;
                if (!string.IsNullOrEmpty(request.CouponCode))
                {
                    coupon = await _couponRepo.GetByCodeAsync(request.CouponCode);
                }

                if (coupon != null)
                {
                    // Voucher cá nhân / hết lượt của khách này thì giảm 0 (không rơi về số frontend gửi lên)
                    discountAmount = await _couponRepo.CanUserUseAsync(coupon, customerId)
                        ? CalculateCouponDiscount(coupon, subtotal) ?? 0
                        : 0;
                }

                var totalAmount = Math.Max(0, subtotal + shippingFee - discountAmount);

                // Tạo order
                var order = new order_model
                {
                    CustomerId = customerId,
                    Status = paymentMethod == "COD" ? OrderStatus.PENDING_CONFIRM : OrderStatus.PENDING_PAYMENT,
                    PaymentMethod = paymentMethod,
                    PaymentStatus = PaymentStatus.NONE,
                    ShippingMethodId = request.ShippingMethodId,
                    ShippingFullName = address.FullName.Trim(),
                    ShippingPhone = address.Phone.Trim(),
                    ShippingAddressLine = address.AddressLine,
                    ShippingWard = address.Ward,
                    ShippingDistrict = address.District,
                    ShippingCity = address.City,
                    ShippingCountry = string.IsNullOrEmpty(address.Country) ? "Vietnam" : address.Country,
                    SubtotalAmount = subtotal,
                    ShippingFee = shippingFee,
                    DiscountAmount = discountAmount,
                    TotalAmount = totalAmount,
                    Note = request.Note
                };

                order = await _orderRepo.CreateAsync(order);

                // Thêm order items (snapshot tên, sku, giá)
                foreach (var cartItem in items)
                {
                    productsDict.TryGetValue(cartItem.ProductId, out var product);
                    string productName = product?.Name ?? "Unknown";
                    string sku = product?.Sku ?? "";

                    if (!string.IsNullOrEmpty(cartItem.ProductVariantId) &&
                        variantsDict.TryGetValue(cartItem.ProductVariantId, out var variant))
                    {
                        productName += $" - {variant.VariantName}";
                        sku = variant.Sku;
                    }

                    await _orderRepo.AddOrderItemAsync(new order_item_model
                    {
                        OrderId = order.Id,
                        ProductId = cartItem.ProductId,
                        ProductVariantId = cartItem.ProductVariantId,
                        ProductName = productName,
                        Sku = sku,
                        Quantity = cartItem.Quantity,
                        UnitPrice = cartItem.UnitPrice,
                        TotalPrice = cartItem.Quantity * cartItem.UnitPrice
                    });
                }

                // Lưu coupon nếu có
                if (coupon != null && discountAmount > 0)
                {
                    await _couponRepo.CreateOrderCouponAsync(new order_coupon_model
                    {
                        OrderId = order.Id,
                        CouponId = coupon.Id,
                        CustomerId = customerId,
                        DiscountAmount = discountAmount
                    });

                    coupon.UsedCount++;
                    await _couponRepo.UpdateAsync(coupon.Id, coupon);
                }

                // Log status
                await _orderRepo.AddStatusLogAsync(new order_status_log_model
                {
                    OrderId = order.Id,
                    OldStatus = null,
                    NewStatus = order.Status,
                    ChangedByUserId = customerId
                });

                if (!string.IsNullOrEmpty(customerId))
                {
                    await _notificationService.CreateNotificationAsync(
                        customerId,
                        "Đặt hàng thành công",
                        $"Đơn hàng #{order.OrderCode} đã được tạo thành công.",
                        "ORDER_STATUS",
                        $"/orders/{order.Id}"
                    );
                }

                // Xóa các món đã đặt khỏi giỏ; chỉ đóng giỏ khi không còn món nào
                foreach (var cartItem in items)
                {
                    await _cartRepo.DeleteCartItemAsync(cartItem.Id);
                }
                if (items.Count == allItems.Count)
                {
                    cart.Status = "converted_to_order";
                    await _cartRepo.UpdateAsync(cart.Id, cart);
                }

                return Ok(new
                {
                    status = 200,
                    message = "Tạo đơn hàng thành công",
                    data = new
                    {
                        OrderId = order.Id,
                        OrderCode = order.OrderCode,
                        Status = order.Status.ToString(),
                        TotalAmount = order.TotalAmount
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating order");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi tạo đơn hàng",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// GET /api/orders - Lấy danh sách đơn hàng của user
        /// </summary>
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> GetOrders([FromQuery] string? customerId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
        {
            try
            {
                // Admin được xem đơn của khách khác, người dùng thường chỉ xem đơn của mình
                if (!User.IsAdmin() || string.IsNullOrEmpty(customerId)) customerId = User.UserId()!;

                if (string.IsNullOrEmpty(customerId))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "customerId là bắt buộc",
                        data = (object?)null
                    });
                }

                var result = await _orderRepo.GetByCustomerIdAsync(customerId, page, pageSize);
                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = result
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting orders");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi lấy danh sách đơn hàng",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// GET /api/orders/{orderId} - Lấy chi tiết đơn hàng
        /// </summary>
        [HttpGet("{orderId}")]
        public async Task<IActionResult> GetOrderDetail(string orderId)
        {
            try
            {
                var order = await _orderRepo.GetByIdAsync(orderId);
                if (order == null)
                {
                    return NotFound(new
                    {
                        status = 404,
                        message = "Không tìm thấy đơn hàng",
                        data = (object?)null
                    });
                }

                if (!User.CanViewOrder(order)) return Denied();

                var items = await _orderRepo.GetOrderItemsAsync(orderId);
                var statusLogs = await _orderRepo.GetStatusLogsAsync(orderId);

                // Batch load products để lấy image và description
                var productIds = items.Select(i => i.ProductId).Distinct().ToList();
                var productsDict = await _productRepo.GetByIdsAsync(productIds);

                // Tạo response items với image và description
                var itemsWithDetails = items.Select(item =>
                {
                    // Thử tìm product bằng ProductId trực tiếp
                    productsDict.TryGetValue(item.ProductId, out var product);
                    
                    // Nếu không tìm thấy, thử tìm bằng cách so sánh Id
                    if (product == null)
                    {
                        product = productsDict.Values.FirstOrDefault(p => p.Id == item.ProductId);
                    }
                    
                    return new
                    {
                        item.Id,
                        item.OrderId,
                        item.ProductId,
                        item.ProductVariantId,
                        item.ProductName,
                        item.Sku,
                        item.Quantity,
                        item.UnitPrice,
                        item.TotalPrice,
                        Image = product?.Image,
                        Description = product?.Description
                    };
                }).ToList();

                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = new
                    {
                        Order = order,
                        Items = itemsWithDetails,
                        StatusLogs = statusLogs
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting order detail");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi lấy chi tiết đơn hàng",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// POST /api/orders/{orderId}/cancel - Khách yêu cầu hủy đơn
        /// </summary>
        [HttpPost("{orderId}/cancel")]
        public async Task<IActionResult> CancelOrder(string orderId)
        {
            try
            {
                var order = await _orderRepo.GetByIdAsync(orderId);
                if (order == null)
                {
                    return NotFound(new
                    {
                        status = 404,
                        message = "Không tìm thấy đơn hàng",
                        data = (object?)null
                    });
                }

                if (!User.CanAccess(order.CustomerId)) return Denied();

                // Workflow lo việc hoàn kho (nếu đã trừ), chuyển thanh toán sang hoàn tiền (nếu đã trả), log và thông báo
                var result = await _workflow.CancelAsync(order, User.UserId(), "Khách hàng yêu cầu hủy", byCustomer: true);
                return StatusCode(result.StatusCode, new
                {
                    status = result.StatusCode,
                    message = result.Message,
                    data = (object?)result.Order
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cancelling order");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi hủy đơn hàng",
                    data = (object?)null
                });
            }
        }
    }
}
