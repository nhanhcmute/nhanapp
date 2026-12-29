using ECommerceAI.DataAccess;
using ECommerceAI.Models.Order;
using ECommerceAI.Models.Payment;
using ECommerceAI.Models.Product;
using ECommerceAI.Models.User;
using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ECommerceAI.Controllers
{
    [ApiController]
    [Authorize(Roles = Roles.Admin)]
    [Route("api/admin/reports")]
    public class AdminReportsController : ControllerBase
    {
        private const int RecentDays = 30;

        private readonly IMongoCollection<order_model> _orders;
        private readonly IMongoCollection<order_item_model> _orderItems;
        private readonly IMongoCollection<product_model> _products;
        private readonly IMongoCollection<user_model> _users;
        private readonly IMongoCollection<BsonDocument> _reviews;
        private readonly ILogger<AdminReportsController> _logger;

        public AdminReportsController(MongoContext context, ILogger<AdminReportsController> logger)
        {
            var db = context.Database;
            _orders = db.GetCollection<order_model>("orders");
            _orderItems = db.GetCollection<order_item_model>("order_items");
            _products = db.GetCollection<product_model>("products");
            _users = db.GetCollection<user_model>("users");
            _reviews = db.GetCollection<BsonDocument>("reviews");
            _logger = logger;
        }

        private static FilterDefinition<order_model> RevenueFilter()
        {
            var ob = Builders<order_model>.Filter;
            return ob.And(
                ob.Nin(o => o.Status, new[] { OrderStatus.CANCELLED, OrderStatus.PAYMENT_FAILED }),
                ob.Ne(o => o.PaymentStatus, PaymentStatus.REFUNDED),
                ob.Or(
                    ob.Eq(o => o.PaymentStatus, PaymentStatus.PAID),
                    ob.Eq(o => o.Status, OrderStatus.COMPLETED)));
        }

        /// <summary>
        /// GET /api/admin/reports/dashboard - Số liệu trang Tổng quan (doanh thu theo kỳ, trạng thái đơn,
        /// top sản phẩm, khách mới, doanh thu 7 tháng gần nhất). Múi giờ tính ngày: UTC+7.
        /// </summary>
        [HttpGet("dashboard")]
        public async Task<IActionResult> GetDashboard()
        {
            try
            {
                var vn = TimeSpan.FromHours(7);
                var nowVn = DateTime.UtcNow + vn;
                var todayStart = nowVn.Date - vn;                                  // 00:00 VN -> UTC
                var monthStart = new DateTime(nowVn.Year, nowVn.Month, 1) - vn;
                var yearStart = new DateTime(nowVn.Year, 1, 1) - vn;

                var revenueOrders = await _orders
                    .Find(RevenueFilter())
                    .Project(o => new { o.Id, o.TotalAmount, o.CreatedAt })
                    .ToListAsync();

                decimal Sum(DateTime from) => revenueOrders.Where(o => o.CreatedAt >= from).Sum(o => o.TotalAmount);

                // Doanh thu 7 tháng gần nhất (kể cả tháng chưa có đơn = 0)
                var monthly = Enumerable.Range(0, 7)
                    .Select(i =>
                    {
                        var startVn = new DateTime(nowVn.Year, nowVn.Month, 1).AddMonths(i - 6);
                        var from = startVn - vn;
                        var to = startVn.AddMonths(1) - vn;
                        return new
                        {
                            year = startVn.Year,
                            month = startVn.Month,
                            revenue = revenueOrders.Where(o => o.CreatedAt >= from && o.CreatedAt < to).Sum(o => o.TotalAmount)
                        };
                    })
                    .ToList();

                // Trạng thái đơn
                var ob = Builders<order_model>.Filter;
                var completed = await _orders.CountDocumentsAsync(ob.Eq(o => o.Status, OrderStatus.COMPLETED));
                var canceled = await _orders.CountDocumentsAsync(ob.Eq(o => o.Status, OrderStatus.CANCELLED));
                var pending = await _orders.CountDocumentsAsync(ob.In(o => o.Status, new[]
                {
                    OrderStatus.PENDING_PAYMENT, OrderStatus.PENDING_CONFIRM, OrderStatus.PAID,
                    OrderStatus.PROCESSING, OrderStatus.SHIPPING
                }));

                // Top 3 sản phẩm bán chạy (theo số lượng, trên đơn tính doanh thu)
                var topProducts = new List<object>();
                var ids = revenueOrders.Select(o => o.Id).ToList();
                if (ids.Count > 0)
                {
                    var items = await _orderItems
                        .Find(Builders<order_item_model>.Filter.In(i => i.OrderId, ids))
                        .Project(i => new { i.ProductId, i.ProductName, i.Quantity })
                        .ToListAsync();

                    topProducts = items
                        .GroupBy(i => i.ProductId)
                        .Select(g => new
                        {
                            name = g.Select(i => i.ProductName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? g.Key,
                            quantity = g.Sum(i => i.Quantity)
                        })
                        .OrderByDescending(x => x.quantity)
                        .Take(3)
                        .Cast<object>()
                        .ToList();
                }

                var ub = Builders<user_model>.Filter;
                var newCustomers = await _users.CountDocumentsAsync(
                    ub.And(ub.Eq(u => u.Role, 2), ub.Gte(u => u.CreatedAt, DateTime.UtcNow.AddDays(-RecentDays))));

                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = new
                    {
                        recentDays = RecentDays,
                        totalRevenue = revenueOrders.Sum(o => o.TotalAmount),
                        revenueToday = Sum(todayStart),
                        revenueMonth = Sum(monthStart),
                        revenueYear = Sum(yearStart),
                        pending,
                        completed,
                        canceled,
                        topProducts,
                        newCustomers,
                        monthlyRevenue = monthly
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error building admin dashboard");
                return StatusCode(500, new { status = 500, message = "Không thể tải tổng quan", error = ex.Message });
            }
        }

        /// <summary>
        /// GET /api/admin/reports/summary - Số liệu thống kê thật từ MongoDB.
        /// Doanh thu chỉ tính đơn đã thanh toán hoặc đã hoàn thành, không tính đơn đã hoàn tiền / huỷ.
        /// </summary>
        [HttpGet("summary")]
        public async Task<IActionResult> GetSummary()
        {
            try
            {
                var since = DateTime.UtcNow.AddDays(-RecentDays);

                // ----- Đơn hàng & doanh thu -----
                var revenueFilter = RevenueFilter();

                var totalOrders = await _orders.CountDocumentsAsync(FilterDefinition<order_model>.Empty);
                var revenueOrders = await _orders
                    .Find(revenueFilter)
                    .Project(o => new { o.Id, o.TotalAmount })
                    .ToListAsync();

                var totalSales = revenueOrders.Sum(o => o.TotalAmount);
                var revenueOrderIds = revenueOrders.Select(o => o.Id).ToList();

                // ----- Sản phẩm bán ra + doanh thu theo danh mục -----
                var productsSold = 0;
                var salesByCategory = new List<object>();

                if (revenueOrderIds.Count > 0)
                {
                    var items = await _orderItems
                        .Find(Builders<order_item_model>.Filter.In(i => i.OrderId, revenueOrderIds))
                        .Project(i => new { i.OrderId, i.ProductId, i.Quantity, i.TotalPrice })
                        .ToListAsync();

                    productsSold = items.Sum(i => i.Quantity);

                    // product_id cũ/seed có thể không phải ObjectId (vd "1"): bỏ qua khi tra danh mục, xếp vào "Khác"
                    var productIds = items.Select(i => i.ProductId)
                        .Where(id => ObjectId.TryParse(id, out _))
                        .Distinct()
                        .ToList();
                    var categories = (await _products
                            .Find(Builders<product_model>.Filter.In(p => p.Id, productIds))
                            .Project(p => new { p.Id, p.Category })
                            .ToListAsync())
                        .ToDictionary(p => p.Id, p => p.Category);

                    salesByCategory = items
                        .GroupBy(i => categories.TryGetValue(i.ProductId, out var c) && !string.IsNullOrWhiteSpace(c) ? c : "Khác")
                        .Select(g => new
                        {
                            category = g.Key,
                            sales = g.Sum(i => i.TotalPrice),
                            orders = g.Select(i => i.OrderId).Distinct().Count()
                        })
                        .OrderByDescending(x => x.sales)
                        .Cast<object>()
                        .ToList();
                }

                // ----- Khách hàng (role = 2) -----
                var ub = Builders<user_model>.Filter;
                var customerFilter = ub.Eq(u => u.Role, 2);
                var totalCustomers = await _users.CountDocumentsAsync(customerFilter);
                var newCustomers = await _users.CountDocumentsAsync(ub.And(customerFilter, ub.Gte(u => u.CreatedAt, since)));
                var activeUsers = await _users.CountDocumentsAsync(ub.And(customerFilter, ub.Gte(u => u.LastLogin, since)));

                // ----- Sản phẩm -----
                var pb = Builders<product_model>.Filter;
                var totalProducts = await _products.CountDocumentsAsync(FilterDefinition<product_model>.Empty);
                var outOfStock = await _products.CountDocumentsAsync(
                    pb.Or(pb.Eq(p => p.Status, "Hết hàng"), pb.Lte(p => p.Quantity, 0)));

                // ----- Đánh giá (collection "reviews", trống nếu chưa có) -----
                var totalReviews = await _reviews.CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);
                double averageRating = 0;
                if (totalReviews > 0)
                {
                    var avg = await _reviews.Aggregate()
                        .Group(new BsonDocument { { "_id", BsonNull.Value }, { "avg", new BsonDocument("$avg", "$rating") } })
                        .FirstOrDefaultAsync();
                    if (avg != null && avg.TryGetValue("avg", out var v) && v.IsNumeric)
                        averageRating = Math.Round(v.ToDouble(), 1);
                }

                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = new
                    {
                        recentDays = RecentDays,
                        totalSales,
                        totalOrders,
                        productsSold,
                        salesByCategory,
                        totalCustomers,
                        newCustomers,
                        activeUsers,
                        totalReviews,
                        averageRating,
                        totalProducts,
                        outOfStockProducts = outOfStock
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error building admin report summary");
                return StatusCode(500, new { status = 500, message = "Không thể tải báo cáo", error = ex.Message });
            }
        }
    }
}
