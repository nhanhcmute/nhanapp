using MongoDB.Bson;
using MongoDB.Driver;
using ECommerceAI.DataAccess;
using ECommerceAI.Models.Coupon;
using ECommerceAI.Models.Engagement;
using ECommerceAI.Models.Order;
using ECommerceAI.Repositories;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Services.Implementations
{
    public class PersonalizationService : IPersonalizationService
    {
        private readonly MongoContext _db;
        private readonly IUserRepo _users;

        public PersonalizationService(MongoContext db, IUserRepo users) { _db = db; _users = users; }

        // _id có thể là ObjectId hoặc chuỗi tùy dữ liệu cũ/mới, nên so khớp cả hai dạng
        private static List<BsonValue> IdValues(IEnumerable<string> ids)
        {
            var list = new List<BsonValue>();
            foreach (var id in ids.Distinct())
            {
                list.Add(id);
                if (ObjectId.TryParse(id, out var oid)) list.Add(oid);
            }
            return list;
        }

        private static readonly string[] DeadStatuses = { "CANCELLED", "PAYMENT_FAILED" };

        /// <summary>Danh sách (pet_type, category) của các sản phẩm khách đã đặt (không tính đơn hủy)</summary>
        private async Task<List<(string PetType, string Category)>> GetPurchasedAsync(IEnumerable<string> customerIds)
        {
            var ids = customerIds.ToList();
            if (ids.Count == 0) return new();

            var orders = _db.Database.GetCollection<BsonDocument>("orders");
            var orderIds = await orders.Find(Builders<BsonDocument>.Filter.In("customer_id", ids) & Builders<BsonDocument>.Filter.Nin("status", DeadStatuses))
                .Project(Builders<BsonDocument>.Projection.Include("_id")).ToListAsync();
            var oidStrings = orderIds.Select(d => d["_id"].ToString()!).ToList();
            if (oidStrings.Count == 0) return new();

            var items = _db.Database.GetCollection<BsonDocument>("order_items");
            var productIds = (await items.Find(Builders<BsonDocument>.Filter.In("order_id", oidStrings))
                .Project(Builders<BsonDocument>.Projection.Include("product_id")).ToListAsync())
                .Select(d => d.GetValue("product_id", "").ToString()!).Where(s => s.Length > 0).ToList();
            if (productIds.Count == 0) return new();

            var products = _db.Database.GetCollection<BsonDocument>("products");
            var found = await products.Find(Builders<BsonDocument>.Filter.In("_id", IdValues(productIds)))
                .Project(Builders<BsonDocument>.Projection.Include("pet_type").Include("category")).ToListAsync();
            var byId = found.ToDictionary(d => d["_id"].ToString()!, d => (d.GetValue("pet_type", "").ToString()!, d.GetValue("category", "").ToString()!));

            // Mua nhiều lần một sản phẩm thì tính nhiều lần (thức ăn mua lặp lại thể hiện rõ nhu cầu)
            return productIds.Where(byId.ContainsKey).Select(id => byId[id]).ToList();
        }

        public async Task<PetPreference> GetPreferenceAsync(string? userId, string? hintPetType)
        {
            double dog = 0, cat = 0;
            var cats = new Dictionary<string, int>();
            var reason = "none";

            if (!string.IsNullOrEmpty(userId))
            {
                var pets = _db.Database.GetCollection<BsonDocument>("pet_profiles");
                var species = await pets.Find(Builders<BsonDocument>.Filter.Eq("ownerId", userId))
                    .Project(Builders<BsonDocument>.Projection.Include("species")).ToListAsync();
                foreach (var d in species)
                {
                    var sp = d.GetValue("species", "").ToString();
                    if (sp == "dog") dog += 3; else if (sp == "cat") cat += 3;
                }
                if (dog + cat > 0) reason = "pets";

                var purchased = await GetPurchasedAsync(new[] { userId });
                foreach (var (petType, category) in purchased)
                {
                    if (petType == "Chó") dog += 2; else if (petType == "Mèo") cat += 2;
                    else if (petType == "Cả hai") { dog += 0.5; cat += 0.5; }
                    if (!string.IsNullOrEmpty(category) && category != "Khác") cats[category] = cats.GetValueOrDefault(category) + 1;
                }
                if (purchased.Count > 0 && reason == "none") reason = "orders";

                var wish = _db.Database.GetCollection<BsonDocument>("wishlists");
                var wishProducts = (await wish.Find(Builders<BsonDocument>.Filter.Eq("user_id", userId))
                    .Project(Builders<BsonDocument>.Projection.Include("product_id")).ToListAsync())
                    .Select(d => d.GetValue("product_id", "").ToString()!).ToList();
                if (wishProducts.Count > 0)
                {
                    var found = await _db.Database.GetCollection<BsonDocument>("products")
                        .Find(Builders<BsonDocument>.Filter.In("_id", IdValues(wishProducts)))
                        .Project(Builders<BsonDocument>.Projection.Include("pet_type")).ToListAsync();
                    foreach (var d in found)
                    {
                        var pt = d.GetValue("pet_type", "").ToString();
                        if (pt == "Chó") dog += 1; else if (pt == "Mèo") cat += 1;
                    }
                }
            }

            // Gợi ý từ những gì khách vừa xem trong phiên này (frontend gửi lên)
            if (hintPetType == "Chó") { dog += 1; if (reason == "none") reason = "browsing"; }
            else if (hintPetType == "Mèo") { cat += 1; if (reason == "none") reason = "browsing"; }

            string? petTypeResult = dog > cat ? "Chó" : cat > dog ? "Mèo" : null;
            return new PetPreference
            {
                PetType = petTypeResult,
                DogScore = dog,
                CatScore = cat,
                TopCategories = cats.OrderByDescending(kv => kv.Value).Take(2).Select(kv => kv.Key).ToList(),
                Reason = reason,
            };
        }

        public async Task<List<string>> GetAudienceUserIdsAsync(string audience)
        {
            // "Tất cả" = mọi tài khoản trừ admin; nhóm chó/mèo chỉ gồm khách có liên quan tới loài đó
            if (audience != "DOG" && audience != "CAT") return await _users.GetNonAdminIdsAsync();
            var customers = await _users.GetNonAdminIdsAsync();

            var species = audience == "DOG" ? "dog" : "cat";
            var petType = audience == "DOG" ? "Chó" : "Mèo";
            var result = new HashSet<string>();

            var pets = _db.Database.GetCollection<BsonDocument>("pet_profiles");
            foreach (var d in await pets.Find(Builders<BsonDocument>.Filter.Eq("species", species))
                .Project(Builders<BsonDocument>.Projection.Include("ownerId")).ToListAsync())
                result.Add(d.GetValue("ownerId", "").ToString()!);

            // Khách đã mua sản phẩm dành cho loài đó
            var productDocs = await _db.Database.GetCollection<BsonDocument>("products")
                .Find(Builders<BsonDocument>.Filter.Eq("pet_type", petType))
                .Project(Builders<BsonDocument>.Projection.Include("_id")).ToListAsync();
            var productIds = productDocs.Select(d => d["_id"].ToString()!).ToList();
            if (productIds.Count > 0)
            {
                var orderIds = (await _db.Database.GetCollection<BsonDocument>("order_items")
                    .Find(Builders<BsonDocument>.Filter.In("product_id", productIds))
                    .Project(Builders<BsonDocument>.Projection.Include("order_id")).ToListAsync())
                    .Select(d => d.GetValue("order_id", "").ToString()!).Distinct().ToList();
                if (orderIds.Count > 0)
                {
                    var owners = await _db.Database.GetCollection<BsonDocument>("orders")
                        .Find(Builders<BsonDocument>.Filter.In("_id", IdValues(orderIds)) & Builders<BsonDocument>.Filter.Nin("status", DeadStatuses))
                        .Project(Builders<BsonDocument>.Projection.Include("customer_id")).ToListAsync();
                    foreach (var d in owners) result.Add(d.GetValue("customer_id", "").ToString()!);
                }
            }

            // Chỉ giữ tài khoản khách thật (hồ sơ mẫu/demo không có trong users)
            var valid = customers.ToHashSet();
            return result.Where(valid.Contains).ToList();
        }
    }

    public static class LoyaltyRules
    {
        public static readonly (string Name, int From, double Multiplier)[] Ranks =
        {
            ("Đồng", 0, 1.0), ("Bạc", 500, 1.1), ("Vàng", 2000, 1.25), ("Kim cương", 5000, 1.5),
        };

        public static (string Name, double Multiplier, int? NextAt, string? NextName) RankFor(int lifetime)
        {
            var idx = 0;
            for (var i = 0; i < Ranks.Length; i++) if (lifetime >= Ranks[i].From) idx = i;
            var next = idx + 1 < Ranks.Length ? Ranks[idx + 1] : default;
            return (Ranks[idx].Name, Ranks[idx].Multiplier, idx + 1 < Ranks.Length ? next.From : null, idx + 1 < Ranks.Length ? next.Name : null);
        }

        // 10.000đ = 1 điểm, nhân theo hạng
        public static int PointsForOrder(decimal total, int lifetime) =>
            (int)Math.Floor((double)(total / 10000m) * RankFor(lifetime).Multiplier);

        public static readonly LoyaltyReward[] Rewards =
        {
            new() { Id = "r100", Name = "Giảm 20.000đ cho đơn từ 200.000đ", Cost = 100, Percent = false, Value = 20000, MinOrder = 200000 },
            new() { Id = "r300", Name = "Giảm 10% (tối đa 100.000đ) cho đơn từ 300.000đ", Cost = 300, Percent = true, Value = 10, MinOrder = 300000, MaxDiscount = 100000 },
            new() { Id = "r600", Name = "Giảm 150.000đ cho đơn từ 500.000đ", Cost = 600, Percent = false, Value = 150000, MinOrder = 500000 },
        };
    }

    public class LoyaltyService : ILoyaltyService
    {
        private const int DailyLikePointCap = 20;

        private readonly ILoyaltyRepo _repo;
        private readonly IEngagementService _engagement;
        private readonly ILogger<LoyaltyService> _logger;

        public LoyaltyService(ILoyaltyRepo repo, IEngagementService engagement, ILogger<LoyaltyService> logger)
        { _repo = repo; _engagement = engagement; _logger = logger; }

        public async Task AwardOrderAsync(order_model order)
        {
            try
            {
                if (string.IsNullOrEmpty(order.CustomerId)) return;
                var account = await _repo.GetAccountAsync(order.CustomerId);
                var points = LoyaltyRules.PointsForOrder(order.TotalAmount, account.LifetimePoints);
                if (points > 0)
                    await _repo.ApplyAsync(order.CustomerId, points, $"Hoàn thành đơn #{order.OrderCode}", $"order:{order.Id}");
            }
            catch (Exception ex) { _logger.LogError(ex, "Không cộng được điểm cho đơn {Order}", order.OrderCode); }
        }

        public async Task AwardPostAsync(string userId)
        {
            try { await _repo.ApplyAsync(userId, 5, "Đăng bài lên Blog", $"post:{userId}:{DateTime.UtcNow.AddHours(7):yyyyMMdd}"); }
            catch (Exception ex) { _logger.LogError(ex, "Không cộng được điểm đăng bài"); }
        }

        public async Task AwardLikeReceivedAsync(string ownerId, string postId, string likerId)
        {
            try
            {
                if (ownerId == likerId) return;
                var dayStart = DateTime.UtcNow.AddHours(7).Date.AddHours(-7);
                if (await _repo.CountTodayAsync(ownerId, "Nhận lượt thích", dayStart) >= DailyLikePointCap) return;
                // Cùng một người thích lại cùng một bài không được cộng thêm
                await _repo.ApplyAsync(ownerId, 1, "Nhận lượt thích trên Blog", $"like:{postId}:{likerId}");
            }
            catch (Exception ex) { _logger.LogError(ex, "Không cộng được điểm lượt thích"); }
        }

        public async Task<string?> RedeemAsync(string userId, string rewardId)
        {
            var reward = LoyaltyRules.Rewards.FirstOrDefault(r => r.Id == rewardId);
            if (reward == null) return null;

            // Trừ điểm trước (atomic); nếu tạo voucher lỗi thì hoàn lại
            if (!await _repo.ApplyAsync(userId, -reward.Cost, $"Đổi quà: {reward.Name}", null)) return null;
            try
            {
                return await _engagement.CreatePersonalCouponAsync(userId, "PAW", reward.Name, reward.Percent, reward.Value, reward.MaxDiscount, reward.MinOrder, 30);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Tạo voucher đổi điểm lỗi, hoàn điểm");
                await _repo.ApplyAsync(userId, reward.Cost, "Hoàn điểm do lỗi đổi quà", null);
                throw;
            }
        }
    }

    public class EngagementService : IEngagementService
    {
        private readonly IPersonalizationService _personalization;
        private readonly INotificationService _notifications;
        private readonly IEventRepo _events;
        private readonly ICouponRepo _coupons;
        private readonly IUserRepo _users;
        private readonly IEmailService _email;
        private readonly IConfiguration _config;
        private readonly ILogger<EngagementService> _logger;

        public EngagementService(IPersonalizationService personalization, INotificationService notifications, IEventRepo events,
            ICouponRepo coupons, IUserRepo users, IEmailService email, IConfiguration config, ILogger<EngagementService> logger)
        {
            _personalization = personalization; _notifications = notifications; _events = events;
            _coupons = coupons; _users = users; _email = email; _config = config; _logger = logger;
        }

        public async Task<int> BroadcastEventAsync(event_model ev)
        {
            var userIds = await _personalization.GetAudienceUserIdsAsync(ev.Audience);
            // Đánh dấu trước khi gửi: nếu 2 tiến trình cùng chạy thì chỉ một bên được gửi
            if (!await _events.TryMarkNotifiedAsync(ev.Id, userIds.Count)) return 0;

            var message = string.IsNullOrWhiteSpace(ev.Summary) ? ev.Title : ev.Summary;
            if (!string.IsNullOrEmpty(ev.CouponCode)) message += $" Mã voucher: {ev.CouponCode}.";
            var count = await _notifications.BroadcastAsync(userIds, $"🎉 {ev.Title}", message, "PROMOTION", $"/events/{ev.Id}");
            _logger.LogInformation("Đã gửi thông báo sự kiện {Event} tới {Count} khách", ev.Title, count);
            return count;
        }

        public async Task SendCareReminderAsync(care_followup_model item, bool alsoEmail)
        {
            var dueText = item.DueDate.ToString("dd/MM/yyyy");
            var message = $"{item.PetName} sắp đến lịch \"{item.Title}\" (hạn {dueText}). Đặt lịch khám để bé luôn khỏe mạnh nhé!";
            await _notifications.CreateNotificationAsync(item.CustomerId, $"🐾 Nhắc lịch chăm sóc cho {item.PetName}", message, "PET_CARE", "/pet-care/appointments");

            if (!alsoEmail) return;
            var user = await _users.GetByIdAsync(item.CustomerId);
            if (user == null || string.IsNullOrWhiteSpace(user.Email)) return;
            var html = $@"<div style='font-family:Arial,sans-serif'>
<h2>🐾 Nhắc lịch chăm sóc cho {System.Net.WebUtility.HtmlEncode(item.PetName)}</h2>
<p>Chào {System.Net.WebUtility.HtmlEncode(user.Name)},</p>
<p>{System.Net.WebUtility.HtmlEncode(message)}</p>
<p>Đội ngũ Nhân's Pet Haven</p></div>";
            await _email.SendAsync(user.Email, $"Nhắc lịch chăm sóc cho {item.PetName}", html);
        }

        public async Task<string> CreatePersonalCouponAsync(string userId, string prefix, string description, bool percent, decimal value, decimal? maxDiscount, decimal minOrder, int validDays)
        {
            // Mã ngẫu nhiên, thử lại nếu trùng
            for (var i = 0; i < 5; i++)
            {
                var code = $"{prefix}-{Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(3))}";
                if (await _coupons.GetByCodeAsync(code) != null) continue;
                await _coupons.CreateAsync(new coupon_model
                {
                    Code = code,
                    Description = description,
                    DiscountType = percent ? DiscountType.PERCENT : DiscountType.FIXED,
                    DiscountValue = value,
                    MaxDiscountAmount = maxDiscount,
                    MinOrderAmount = minOrder,
                    StartDate = DateTime.UtcNow.AddMinutes(-1),
                    EndDate = DateTime.UtcNow.AddDays(validDays),
                    UsageLimit = 1,
                    PerUserLimit = 1,
                    OwnerUserId = userId,
                    Status = "active",
                });
                return code;
            }
            throw new InvalidOperationException("Không tạo được mã voucher duy nhất");
        }
    }
}
