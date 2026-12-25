using MongoDB.Driver;
using ECommerceAI.DataAccess;
using ECommerceAI.Models.Order;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Services.Implementations
{
    /// <summary>Chia khách thành các nhóm để admin gửi thông báo đúng đối tượng</summary>
    public interface ICustomerSegmentService
    {
        /// <summary>ALL | DOG | CAT | NEW | LOYAL | TOP | INACTIVE | NEVER_BOUGHT. Trả null nếu mã nhóm không hợp lệ.</summary>
        Task<List<string>?> ResolveAsync(string segment);
    }

    public class CustomerSegmentService : ICustomerSegmentService
    {
        public const int NewDays = 30;
        public const int LoyalDays = 365;
        public const int TopCount = 10;
        public const int InactiveDays = 60;

        public static readonly string[] Segments = { "ALL", "DOG", "CAT", "NEW", "LOYAL", "TOP", "INACTIVE", "NEVER_BOUGHT" };

        private readonly IPersonalizationService _personalization;
        private readonly IUserRepo _users;
        private readonly IMongoCollection<order_model> _orders;

        public CustomerSegmentService(IPersonalizationService personalization, IUserRepo users, MongoContext mongo)
        {
            _personalization = personalization;
            _users = users;
            _orders = mongo.Database.GetCollection<order_model>("orders");
        }

        private sealed record OrderLite(string? CustomerId, OrderStatus Status, decimal Total, DateTime CreatedAt);

        public async Task<List<string>?> ResolveAsync(string segment)
        {
            if (!Segments.Contains(segment)) return null;
            if (segment is "ALL" or "DOG" or "CAT") return await _personalization.GetAudienceUserIdsAsync(segment);

            var now = DateTime.UtcNow;
            var joined = await _users.GetNonAdminJoinDatesAsync();

            if (segment == "NEW") return joined.Where(j => j.CreatedAt >= now.AddDays(-NewDays)).Select(j => j.Id).ToList();
            if (segment == "LOYAL") return joined.Where(j => j.CreatedAt <= now.AddDays(-LoyalDays)).Select(j => j.Id).ToList();

            // Đơn hợp lệ = không bị hủy / lỗi thanh toán
            var orders = (await _orders.Find(o => o.Status != OrderStatus.CANCELLED && o.Status != OrderStatus.PAYMENT_FAILED)
                .Project(o => new OrderLite(o.CustomerId, o.Status, o.TotalAmount, o.CreatedAt)).ToListAsync())
                .Where(o => !string.IsNullOrEmpty(o.CustomerId)).ToList();
            var ids = joined.Select(j => j.Id).ToHashSet();
            var byCustomer = orders.Where(o => ids.Contains(o.CustomerId!)).GroupBy(o => o.CustomerId!).ToDictionary(g => g.Key, g => g.ToList());

            return segment switch
            {
                // Khách tiêu biểu: chi nhiều nhất trên các đơn đã hoàn thành
                "TOP" => byCustomer
                    .Select(kv => (Id: kv.Key, Spent: kv.Value.Where(o => o.Status == OrderStatus.COMPLETED).Sum(o => o.Total)))
                    .Where(x => x.Spent > 0).OrderByDescending(x => x.Spent).Take(TopCount).Select(x => x.Id).ToList(),
                // Đã từng mua nhưng lần mua gần nhất cách đây quá InactiveDays ngày
                "INACTIVE" => byCustomer.Where(kv => kv.Value.Max(o => o.CreatedAt) < now.AddDays(-InactiveDays)).Select(kv => kv.Key).ToList(),
                "NEVER_BOUGHT" => ids.Where(id => !byCustomer.ContainsKey(id)).ToList(),
                _ => new List<string>(),
            };
        }
    }
}
