using backend.Tests.Support;
using ECommerceAI.Controllers;
using ECommerceAI.DTOs.Cart;
using ECommerceAI.DTOs.VetAi;
using ECommerceAI.Models.Cart;
using ECommerceAI.Models.Order;
using ECommerceAI.Models.Settings;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Auth;
using ECommerceAI.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using static backend.Tests.Support.TestHelpers;

namespace backend.Tests.Controllers
{
    public class OwnershipTests
    {
        private readonly Mock<IOrderRepo> _orders = new();
        private readonly Mock<IOrderWorkflowService> _workflow = new();
        private readonly Mock<ICartRepo> _carts = new();

        public OwnershipTests()
        {
            _orders.Setup(r => r.GetByIdAsync("o1"))
                .ReturnsAsync(new order_model { Id = "o1", CustomerId = "alice", Status = OrderStatus.PENDING_CONFIRM });
        }

        private OrderController Orders() => new(
            _orders.Object, _carts.Object, Mock.Of<IProductRepo>(), Mock.Of<IInventoryRepo>(), Mock.Of<IShippingRepo>(),
            Mock.Of<ICouponRepo>(), Mock.Of<INotificationService>(), _workflow.Object, NullLogger<OrderController>.Instance);

        private CartController Cart() => new(
            _carts.Object, Mock.Of<IProductRepo>(), Mock.Of<IInventoryRepo>(), NullLogger<CartController>.Instance);

        private static int StatusOf(IActionResult result) => Assert.IsAssignableFrom<ObjectResult>(result).StatusCode ?? 200;

        [Fact]
        public async Task Other_customer_cannot_view_or_cancel_an_order()
        {
            Assert.Equal(403, StatusOf(await Orders().As(User("bob")).GetOrderDetail("o1")));
            Assert.Equal(403, StatusOf(await Orders().As(User("bob")).CancelOrder("o1")));
            Assert.Equal(401, StatusOf(await Orders().As(Anonymous()).CancelOrder("o1")));
            _workflow.Verify(w => w.CancelAsync(It.IsAny<order_model>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<bool>()), Times.Never);
        }

        [Fact]
        public async Task Order_list_ignores_the_customer_id_sent_by_a_customer()
        {
            await Orders().As(User("bob")).GetOrders("alice");

            _orders.Verify(r => r.GetByCustomerIdAsync("bob", 1, 10), Times.Once);
            _orders.Verify(r => r.GetByCustomerIdAsync("alice", It.IsAny<int>(), It.IsAny<int>()), Times.Never);
        }

        [Fact]
        public async Task Cart_is_chosen_from_the_token_not_the_query()
        {
            await Cart().As(User("bob")).GetCart("alice", "alice-session");

            _carts.Verify(r => r.FindActiveCartAsync("bob", null), Times.Once);
        }

        [Fact]
        public async Task Item_in_someone_elses_cart_cannot_be_changed_or_deleted()
        {
            _carts.Setup(r => r.GetCartItemByIdAsync("i1")).ReturnsAsync(new cart_item_model { Id = "i1", CartId = "alice-cart" });
            _carts.Setup(r => r.FindActiveCartAsync("bob", null)).ReturnsAsync(new cart_model { Id = "bob-cart" });
            var bob = Cart().As(User("bob"));

            Assert.Equal(404, StatusOf(await bob.UpdateCartItem("i1", new UpdateCartItemRequest { Quantity = 5 }, null)));
            Assert.Equal(404, StatusOf(await bob.DeleteCartItem("i1", null)));
            _carts.Verify(r => r.DeleteCartItemAsync(It.IsAny<string>()), Times.Never);
            _carts.Verify(r => r.UpdateCartItemAsync(It.IsAny<string>(), It.IsAny<cart_item_model>()), Times.Never);
        }

        [Theory]
        [InlineData(Roles.Customer, "")]
        [InlineData(Roles.Admin, "secret-key")]
        public async Task Only_admin_receives_the_store_api_key(string role, string expected)
        {
            var repo = new Mock<ISettingsRepo>();
            repo.Setup(r => r.GetAsync()).ReturnsAsync(new store_settings_model { ApiKey = "secret-key" });
            var controller = new settings_controller(repo.Object, NullLogger<settings_controller>.Instance).As(User("u", role));

            var result = await controller.get().Read();

            Assert.Equal(expected, result.Data.GetProperty("apiKey").GetString());
        }

        [Fact]
        public async Task Emergency_questions_are_never_rate_limited()
        {
            var ai = new Mock<IVetAiService>();
            ai.Setup(a => a.ChatAsync(It.IsAny<VetAiChatRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(new VetAiChatResponse());
            var controller = new vet_ai_controller(ai.Object, new MemoryCache(new MemoryCacheOptions()), NullLogger<vet_ai_controller>.Instance).As(Anonymous());
            Task<ApiResult> Ask(string text) => controller.chat(
                new VetAiChatRequest { Messages = { new VetAiChatMessage { Role = "user", Content = text } } }, default).Read();

            for (var i = 0; i < 30; i++) Assert.Equal(200, (await Ask("bé ăn ít")).Status);

            Assert.Equal(429, (await Ask("bé ăn ít")).Status);
            Assert.Equal(200, (await Ask("be bi co giat")).Status);
        }
    }
}
