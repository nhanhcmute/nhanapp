using System.Reflection;
using ECommerceAI.Controllers;
using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace backend.Tests.Auth
{
    /// <summary>
    /// Bảng quyền của toàn bộ API. Thêm API mới mà quên khai báo ở đây thì test sẽ fail,
    /// để không vô tình để API mở.
    /// </summary>
    public class EndpointAuthorizationTests
    {
        private const string Public = "public";
        private const string LoggedIn = "user";
        private const string Admin = "admin";
        private const string Shipper = "admin-or-shipper";

        private static readonly Dictionary<string, string> Expected = Build();

        private static Dictionary<string, string> Build()
        {
            var map = new Dictionary<string, string>();
            void Add(string controller, string access, params string[] actions)
            {
                foreach (var action in actions) map.Add($"{controller}.{action}", access);
            }

            Add("AdminOrderController", Admin, "GetOrders", "GetOrderDetail", "UpdateOrder", "ConfirmOrder", "ShipOrder", "CompleteOrder", "CancelOrder", "RefundOrder");
            Add("ShipperController", Shipper, "GetAvailableOrders", "AcceptOrder", "GetMyOrders", "CompleteOrder", "CancelOrder", "FailOrder", "GetHistory");
            Add("NotificationController", LoggedIn, "GetNotifications", "GetUnreadCount", "MarkAsRead", "MarkAllAsRead", "Delete", "DeleteRead");
            // Giỏ hàng / đặt hàng cho cả khách vãng lai; quyền trên từng đơn được kiểm tra trong action
            Add("CartController", Public, "GetCart", "AddCartItem", "UpdateCartItem", "DeleteCartItem", "ClearCart");
            Add("CheckoutController", Public, "Preview");
            Add("OrderController", Public, "CreateOrder", "GetOrderDetail", "CancelOrder");
            Add("OrderController", LoggedIn, "GetOrders");
            Add("PaymentController", Public, "GetPaymentMethods", "InitPayment", "MoMoIpn", "MoMoReturn", "GetPaymentStatus");
            Add("PaymentController", Admin, "Webhook");
            Add("address_controller", LoggedIn, "get_all_by_user", "get_by_id", "create", "update", "delete", "set_default");
            Add("cat_controller", Public, "get_all", "get_by_id", "get_by_cat_id", "get_paged", "search");
            Add("cat_controller", Admin, "Create", "Update", "delete", "bulk_import");
            Add("dog_controller", Public, "get_all", "get_paged", "get_by_id", "search");
            Add("import_pets_controller", Admin, "ImportAll", "ImportFromApi", "ImportProductsFromApi", "ForceImportAll");
            Add("pet_care_controller", Public, "get_doctors", "get_articles", "get_article", "get_overview", "get_booked_slots");
            Add("pet_care_controller", LoggedIn, "save_pet", "add_visit", "add_care_item", "complete_care_item", "create_appointment", "cancel_appointment");
            Add("pet_care_controller", Admin, "get_cases", "update_case");
            Add("product_controller", Public, "get_all", "get_by_id", "search", "get_sorted", "get_paged");
            Add("product_controller", Admin, "create", "update", "delete");
            Add("settings_controller", Public, "get");
            Add("settings_controller", Admin, "update");
            Add("user_controller", Public, "login", "signup", "forgot_password", "reset_password", "check_username", "check_email", "send_otp", "verify_otp");
            Add("user_controller", LoggedIn, "getUserLogin", "change_password");
            Add("user_controller", Admin, "count_customers");
            Add("vet_ai_controller", Public, "chat", "feedback");
            Add("AdminReportsController", Admin, "GetSummary", "GetDashboard");
            Add("AdminUsersController", Admin,"Customers", "List", "SetRole", "Delete");
            Add("AdminNotificationsController", Admin, "AudienceCount", "History", "Send");
            // Sự kiện, voucher, chăm sóc định kỳ, gợi ý, yêu thích, điểm thưởng, blog
            Add("EventsController", Public, "List", "Get");
            Add("AdminEventsController", Admin, "List", "Create", "Update", "Publish", "Unpublish", "Delete", "Coupons", "SetCouponStatus");
            Add("CouponsController", Public, "Available");
            Add("CouponsController", LoggedIn, "Mine", "Claim");
            Add("CareFollowupController", Admin, "List", "Stats", "Customers", "Create", "Update", "Remind", "Complete", "Skip", "Delete");
            Add("MyCareFollowupController", LoggedIn, "Mine");
            Add("RecommendationController", Public, "Get");
            Add("WishlistController", LoggedIn, "List", "Ids", "Add", "Remove");
            Add("LoyaltyController", LoggedIn, "Get", "Redeem");
            Add("BlogController", Public, "Posts", "Comments", "PetOfWeek", "Image");
            Add("BlogController", LoggedIn, "CreatePost", "DeletePost", "Like", "Report", "AddComment", "DeleteComment");
            Add("BlogController", Admin, "AdminPosts", "SetVisibility");
            return map;
        }

        private static IEnumerable<(string Name, string Access)> Actual() =>
            from type in typeof(user_controller).Assembly.GetTypes()
            where typeof(ControllerBase).IsAssignableFrom(type) && !type.IsAbstract
            from method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            where method.GetCustomAttributes<HttpMethodAttribute>().Any()
            select ($"{type.Name}.{method.Name}", AccessOf(type, method));

        private static string AccessOf(Type type, MethodInfo method)
        {
            if (method.GetCustomAttribute<AllowAnonymousAttribute>() != null) return Public;
            var rules = type.GetCustomAttributes<AuthorizeAttribute>().Concat(method.GetCustomAttributes<AuthorizeAttribute>()).ToList();
            if (rules.Count == 0) return Public;
            if (rules.Any(r => r.Roles == Roles.Admin)) return Admin;
            if (rules.Any(r => r.Roles == Roles.AdminOrShipper)) return Shipper;
            return rules.All(r => r.Roles == null) ? LoggedIn : "unknown";
        }

        [Fact]
        public void Every_endpoint_has_the_expected_access_level()
        {
            var actual = Actual().ToDictionary(e => e.Name, e => e.Access);

            var problems = actual
                .Where(e => !Expected.TryGetValue(e.Key, out var access) || access != e.Value)
                .Select(e => $"{e.Key}: thực tế {e.Value}, mong đợi {Expected.GetValueOrDefault(e.Key, "(chưa khai báo)")}")
                .Concat(Expected.Keys.Except(actual.Keys).Select(k => $"{k}: không còn tồn tại"))
                .ToList();

            Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
        }
    }
}
