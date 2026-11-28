using backend.Tests.Support;
using ECommerceAI.Models.Order;
using ECommerceAI.Services.Auth;
using static backend.Tests.Support.TestHelpers;

namespace backend.Tests.Auth
{
    public class AccessRulesTests
    {
        [Fact]
        public void Owner_and_admin_can_access_others_cannot()
        {
            Assert.True(User("alice").CanAccess("alice"));
            Assert.True(User("root", Roles.Admin).CanAccess("alice"));
            Assert.False(User("bob").CanAccess("alice"));
            Assert.False(Anonymous().CanAccess("alice"));
            // Đơn của khách vãng lai không có chủ
            Assert.True(Anonymous().CanAccess(null));
        }

        [Fact]
        public void Logged_in_shopper_is_always_identified_by_the_token()
        {
            Assert.Equal(("alice", null), User("alice").Shopper("someone-elses-session"));
            Assert.Equal((null, "session-1"), Anonymous().Shopper("session-1"));
        }

        [Theory]
        [InlineData(null, OrderStatus.PROCESSING, true)]
        [InlineData(null, OrderStatus.PAID, true)]
        [InlineData(null, OrderStatus.PENDING_CONFIRM, false)]
        [InlineData("shipper-1", OrderStatus.SHIPPING, true)]
        [InlineData("shipper-1", OrderStatus.COMPLETED, true)]
        [InlineData("shipper-2", OrderStatus.SHIPPING, false)]
        public void Shipper_views_only_waiting_or_own_orders(string? assigned, OrderStatus status, bool allowed)
        {
            var order = new order_model { CustomerId = "alice", ShipperId = assigned, Status = status };

            Assert.Equal(allowed, User("shipper-1", Roles.Shipper).CanViewOrder(order));
        }

        [Fact]
        public void Customer_cannot_view_a_waiting_order_of_someone_else()
        {
            var order = new order_model { CustomerId = "alice", Status = OrderStatus.PROCESSING };

            Assert.True(User("alice").CanViewOrder(order));
            Assert.False(User("bob").CanViewOrder(order));
        }
    }
}
