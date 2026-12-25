using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.DTOs.Checkout;
using ECommerceAI.Models.Cart;
using ECommerceAI.Models.Order;
using ECommerceAI.Models.Coupon;

namespace ECommerceAI.Controllers
{
    [ApiController]
    [Route("api/checkout")]
    public class CheckoutController : ControllerBase
    {
        private readonly ICartRepo _cartRepo;
        private readonly IProductRepo _productRepo;
        private readonly IInventoryRepo _inventoryRepo;
        private readonly IShippingRepo _shippingRepo;
        private readonly ICouponRepo _couponRepo;
        private readonly ILogger<CheckoutController> _logger;

        public CheckoutController(
            ICartRepo cartRepo,
            IProductRepo productRepo,
            IInventoryRepo inventoryRepo,
            IShippingRepo shippingRepo,
            ICouponRepo couponRepo,
            ILogger<CheckoutController> logger)
        {
            _cartRepo = cartRepo;
            _productRepo = productRepo;
            _inventoryRepo = inventoryRepo;
            _shippingRepo = shippingRepo;
            _couponRepo = couponRepo;
            _logger = logger;
        }

        /// <summary>
        /// POST /api/checkout/preview - Tính toán giá, phí ship, coupon
        /// </summary>
        [HttpPost("preview")]
        public async Task<IActionResult> Preview([FromBody] CheckoutPreviewRequest request, [FromQuery] string? customerId, [FromQuery] string? sessionId)
        {
            try
            {
                (customerId, sessionId) = User.Shopper(sessionId);
                // Lấy cart
                var cart = await _cartRepo.FindActiveCartAsync(customerId, sessionId);

                if (cart == null)
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Giỏ hàng trống",
                        data = (object?)null
                    });
                }

                var items = await _cartRepo.GetCartItemsAsync(cart.Id);
                if (!items.Any())
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Giỏ hàng trống",
                        data = (object?)null
                    });
                }

                // Tính subtotal
                decimal subtotal = 0;
                foreach (var item in items)
                {
                    subtotal += item.Quantity * item.UnitPrice;
                }

                // Tính shipping fee
                decimal shippingFee = 0;
                if (!string.IsNullOrEmpty(request.ShippingMethodId))
                {
                    var shippingMethod = await _shippingRepo.GetByIdAsync(request.ShippingMethodId);
                    if (shippingMethod != null && shippingMethod.IsActive)
                    {
                        shippingFee = shippingMethod.BaseFee;
                    }
                }

                // Tính discount từ coupon (dùng chung logic với lúc tạo đơn để 2 bên ra cùng 1 số)
                decimal discountAmount = 0;
                if (!string.IsNullOrEmpty(request.CouponCode))
                {
                    var coupon = await _couponRepo.GetByCodeAsync(request.CouponCode);
                    discountAmount = coupon != null && await _couponRepo.CanUserUseAsync(coupon, customerId)
                        ? OrderController.CalculateCouponDiscount(coupon, subtotal) ?? 0
                        : 0;
                }

                var totalAmount = Math.Max(0, subtotal + shippingFee - discountAmount);

                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = new CheckoutPreviewResponse
                    {
                        SubtotalAmount = subtotal,
                        ShippingFee = shippingFee,
                        DiscountAmount = discountAmount,
                        TotalAmount = totalAmount,
                        CouponCode = request.CouponCode,
                        ShippingMethodId = request.ShippingMethodId
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error previewing checkout");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi tính toán",
                    data = (object?)null
                });
            }
        }
    }
}

