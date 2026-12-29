using ECommerceAI.Models.Order;
using ECommerceAI.Models.Payment;
using ECommerceAI.Models.Product;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Implementations;
using ECommerceAI.Services.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace backend.Tests.Services
{
    public class OrderWorkflowServiceTests
    {
        private readonly Mock<IOrderRepo> _orders = new();
        private readonly Mock<IPaymentRepo> _payments = new();
        private readonly Mock<IInventoryRepo> _inventory = new();
        private readonly Mock<INotificationService> _notifications = new();
        private readonly Mock<ILoyaltyService> _loyalty = new();
        private readonly List<inventory_movement_model> _movements = new();

        public OrderWorkflowServiceTests()
        {
            _orders.Setup(r => r.GetOrderItemsAsync("o1")).ReturnsAsync(new[]
            {
                new order_item_model { ProductId = "p1", ProductName = "Hạt", Quantity = 2 },
                new order_item_model { ProductId = "p2", ProductName = "Pate", Quantity = 1 },
            });
            _inventory.Setup(r => r.GetMovementsByReferenceAsync("order", "o1")).ReturnsAsync(() => _movements.ToList());
            _inventory.Setup(r => r.CreateMovementAsync(It.IsAny<inventory_movement_model>()))
                .ReturnsAsync((inventory_movement_model m) => { _movements.Add(m); return m; });
            _inventory.Setup(r => r.TryDecrementProductStockAsync(It.IsAny<string>(), It.IsAny<int>())).ReturnsAsync(true);
        }

        private OrderWorkflowService Workflow() => new(
            _orders.Object, _payments.Object, _inventory.Object, _notifications.Object,
            new MemoryCache(new MemoryCacheOptions()), _loyalty.Object, NullLogger<OrderWorkflowService>.Instance);

        private static order_model Order(OrderStatus status, string method = "COD") => new()
        {
            Id = "o1", OrderCode = "DH1", CustomerId = "bob", Status = status, PaymentMethod = method, TotalAmount = 120000,
        };

        [Fact]
        public async Task Confirming_deducts_stock_once()
        {
            var order = Order(OrderStatus.PENDING_CONFIRM);

            var result = await Workflow().ConfirmAsync(order, "admin");

            Assert.True(result.Success);
            Assert.Equal(OrderStatus.PROCESSING, order.Status);
            Assert.Null(await Workflow().DeductStockAsync(order));
            _inventory.Verify(r => r.TryDecrementProductStockAsync("p1", 2), Times.Once);
        }

        [Fact]
        public async Task Not_enough_stock_returns_what_was_already_taken()
        {
            _inventory.Setup(r => r.TryDecrementProductStockAsync("p2", 1)).ReturnsAsync(false);
            var order = Order(OrderStatus.PENDING_CONFIRM);

            var result = await Workflow().ConfirmAsync(order, "admin");

            Assert.False(result.Success);
            Assert.Equal(OrderStatus.PENDING_CONFIRM, order.Status);
            Assert.Empty(_movements);
            _inventory.Verify(r => r.IncrementProductStockAsync("p1", 2), Times.Once);
        }

        [Fact]
        public async Task Cancelling_a_confirmed_order_restores_stock()
        {
            var order = Order(OrderStatus.PENDING_CONFIRM);
            await Workflow().ConfirmAsync(order, "admin");

            var result = await Workflow().CancelAsync(order, "admin", "hết hàng", byCustomer: false);

            Assert.True(result.Success);
            Assert.Equal(OrderStatus.CANCELLED, order.Status);
            Assert.Equal(0, _movements.Sum(m => m.ChangeQuantity));
        }

        [Theory]
        [InlineData(OrderStatus.PROCESSING)]
        [InlineData(OrderStatus.SHIPPING)]
        [InlineData(OrderStatus.COMPLETED)]
        public async Task Customer_cannot_cancel_once_the_shop_started(OrderStatus status) =>
            Assert.False((await Workflow().CancelAsync(Order(status), "bob", null, byCustomer: true)).Success);

        [Fact]
        public async Task Cancelling_a_paid_order_marks_it_refunded()
        {
            var order = Order(OrderStatus.PAID, "MOMO");
            order.PaymentStatus = PaymentStatus.PAID;

            await Workflow().CancelAsync(order, "bob", null, byCustomer: true);

            Assert.Equal(PaymentStatus.REFUNDED, order.PaymentStatus);
        }

        [Fact]
        public async Task Completing_a_cod_order_collects_money_and_awards_points()
        {
            var order = Order(OrderStatus.SHIPPING);

            var result = await Workflow().CompleteAsync(order, "shipper");

            Assert.True(result.Success);
            Assert.Equal(PaymentStatus.PAID, order.PaymentStatus);
            _payments.Verify(r => r.CreateAsync(It.Is<payment_model>(p => p.Amount == 120000)), Times.Once);
            _loyalty.Verify(r => r.AwardOrderAsync(order), Times.Once);
        }

        [Theory]
        [InlineData(OrderStatus.PENDING_CONFIRM)]
        [InlineData(OrderStatus.CANCELLED)]
        public async Task Only_shipping_orders_can_be_completed(OrderStatus status) =>
            Assert.False((await Workflow().CompleteAsync(Order(status), "shipper")).Success);

        [Fact]
        public async Task Cod_order_cannot_be_marked_paid_in_advance() =>
            Assert.False((await Workflow().MarkPaidAsync(Order(OrderStatus.PENDING_PAYMENT), "admin")).Success);

        [Fact]
        public async Task Online_payment_moves_the_order_to_paid()
        {
            var order = Order(OrderStatus.PENDING_PAYMENT, "MOMO");

            var result = await Workflow().MarkPaidAsync(order, "gateway");

            Assert.True(result.Success);
            Assert.Equal(OrderStatus.PAID, order.Status);
        }

        [Fact]
        public async Task Refunding_a_completed_order_restores_stock()
        {
            var order = Order(OrderStatus.PENDING_CONFIRM);
            await Workflow().ConfirmAsync(order, "admin");
            await Workflow().ShipAsync(order, "admin");
            await Workflow().CompleteAsync(order, "shipper");

            var result = await Workflow().ChangeStatusAsync(order, OrderStatus.CANCELLED, "admin", null);

            Assert.True(result.Success);
            Assert.Equal(0, _movements.Sum(m => m.ChangeQuantity));
        }

        [Fact]
        public async Task Changing_to_the_same_status_fails() =>
            Assert.False((await Workflow().ChangeStatusAsync(Order(OrderStatus.PAID), OrderStatus.PAID, "admin", null)).Success);
    }
}
