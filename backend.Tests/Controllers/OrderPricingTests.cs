using System.Text.Json;
using backend.Tests.Support;
using ECommerceAI.Controllers;
using ECommerceAI.DTOs.Checkout;
using ECommerceAI.Models.Cart;
using ECommerceAI.Models.Order;
using ECommerceAI.Models.Product;
using ECommerceAI.Models.Shipping;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using static backend.Tests.Support.TestHelpers;

namespace backend.Tests.Controllers
{
    /// <summary>D04: giá tiền của đơn do server tính, mọi số tiền client gửi lên đều bị bỏ qua</summary>
    public class OrderPricingTests
    {
        private readonly Mock<IOrderRepo> _orders = new();
        private readonly Mock<ICartRepo> _carts = new();
        private readonly Mock<IProductRepo> _products = new();
        private readonly Mock<IShippingRepo> _shipping = new();
        private readonly Mock<ICouponRepo> _coupons = new();
        private order_model? _saved;

        public OrderPricingTests()
        {
            _orders.Setup(r => r.CreateAsync(It.IsAny<order_model>()))
                .ReturnsAsync((order_model o) => _saved = o);
        }

        private void CartWith(decimal unitPrice, int quantity = 1)
        {
            var cart = new cart_model { Id = "c1", CustomerId = "bob" };
            _carts.Setup(r => r.FindActiveCartAsync("bob", null)).ReturnsAsync(cart);
            _carts.Setup(r => r.GetCartItemsAsync("c1")).ReturnsAsync(new[]
            {
                new cart_item_model { Id = "i1", CartId = "c1", ProductId = "p1", Quantity = quantity, UnitPrice = unitPrice }
            });
            _products.Setup(r => r.GetByIdsAsync(It.IsAny<IEnumerable<string>>()))
                .ReturnsAsync(new Dictionary<string, product_model> { ["p1"] = new() { Id = "p1", Name = "Hạt", Quantity = 100 } });
        }

        private OrderController Orders() => new(
            _orders.Object, _carts.Object, _products.Object, Mock.Of<IInventoryRepo>(), _shipping.Object,
            _coupons.Object, Mock.Of<INotificationService>(), Mock.Of<IOrderWorkflowService>(),
            NullLogger<OrderController>.Instance);

        private static CreateOrderRequest Request(string? shippingMethod, string? coupon = null) => new()
        {
            PaymentMethod = "COD",
            ShippingMethodId = shippingMethod,
            CouponCode = coupon,
            ShippingAddress = new ShippingAddressRequest { FullName = "Bob", Phone = "0900000000", AddressLine = "1 Lê Lợi", City = "HCM" },
        };

        private Task<ApiResult> Place(CreateOrderRequest request) =>
            Orders().As(User("bob")).CreateOrder(request, null, null).Read();

        [Fact]
        public void Request_has_no_field_for_client_supplied_money()
        {
            var props = typeof(CreateOrderRequest).GetProperties().Select(p => p.Name).ToList();

            Assert.DoesNotContain("ShippingFee", props);
            Assert.DoesNotContain("DiscountAmount", props);
        }

        [Fact]
        public async Task Shipping_fee_and_discount_in_the_json_body_are_ignored()
        {
            // Đúng thứ kẻ tấn công gửi: body có shippingFee = 0 và discountAmount bằng cả đơn
            const string body = """
                {"paymentMethod":"COD","shippingMethodId":"standard","shippingFee":0,"discountAmount":99999999,
                 "shippingAddress":{"fullName":"Bob","phone":"0900000000","addressLine":"1 Lê Lợi","city":"HCM"}}
                """;
            var request = JsonSerializer.Deserialize<CreateOrderRequest>(body, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            CartWith(100000);

            var result = await Place(request);

            Assert.Equal(200, result.Status);
            Assert.Equal(20000, _saved!.ShippingFee);
            Assert.Equal(0, _saved.DiscountAmount);
            Assert.Equal(120000, _saved.TotalAmount);
        }

        [Theory]
        [InlineData("standard", 100000, 20000)]
        [InlineData("express", 100000, 50000)]
        [InlineData("EXPRESS", 100000, 50000)]
        [InlineData("standard", 500000, 0)]   // đủ ngưỡng miễn phí ship
        [InlineData("express", 499999, 50000)]
        public async Task Shipping_fee_for_known_codes_comes_from_the_server_price_list(string code, int unitPrice, int expectedFee)
        {
            CartWith(unitPrice);

            var result = await Place(Request(code));

            Assert.Equal(200, result.Status);
            Assert.Equal(expectedFee, _saved!.ShippingFee);
            Assert.Equal(unitPrice + expectedFee, _saved.TotalAmount);
        }

        [Fact]
        public async Task Unknown_shipping_method_is_rejected_instead_of_priced_at_zero()
        {
            CartWith(100000);

            var result = await Place(Request("free-forever"));

            Assert.Equal(400, result.Status);
            _orders.Verify(r => r.CreateAsync(It.IsAny<order_model>()), Times.Never);
        }

        [Fact]
        public async Task Active_shipping_method_in_the_database_takes_priority_over_the_price_list()
        {
            CartWith(100000);
            _shipping.Setup(r => r.GetByIdAsync("m1"))
                .ReturnsAsync(new shipping_method_model { Id = "m1", Code = "standard", BaseFee = 33000, IsActive = true });

            await Place(Request("m1"));

            Assert.Equal(33000, _saved!.ShippingFee);
        }

        [Fact]
        public async Task Unknown_coupon_code_gives_no_discount()
        {
            CartWith(100000);
            _coupons.Setup(r => r.GetByCodeAsync("FAKE50")).ReturnsAsync((ECommerceAI.Models.Coupon.coupon_model?)null);

            var result = await Place(Request("standard", "FAKE50"));

            Assert.Equal(200, result.Status);
            Assert.Equal(0, _saved!.DiscountAmount);
            Assert.Equal(120000, _saved.TotalAmount);
        }
    }
}
