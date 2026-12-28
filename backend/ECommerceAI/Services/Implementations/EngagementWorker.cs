using MongoDB.Bson;
using MongoDB.Driver;
using ECommerceAI.DataAccess;
using ECommerceAI.Models.Engagement;
using ECommerceAI.Repositories;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Services.Implementations
{
    /// <summary>
    /// Việc chạy nền mỗi giờ: gửi sự kiện đã đến giờ, nhắc lịch chăm sóc định kỳ, chúc mừng sinh nhật thú cưng,
    /// báo sản phẩm yêu thích giảm giá / sắp hết. Mọi việc đều idempotent (có cờ/khóa đánh dấu) nên chạy lại hay
    /// chạy trên nhiều instance cũng không gửi trùng.
    /// </summary>
    public class EngagementWorker : BackgroundService
    {
        private const int ReminderDaysAhead = 7;
        private const int LowStockThreshold = 5;

        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<EngagementWorker> _logger;

        public EngagementWorker(IServiceScopeFactory scopes, ILogger<EngagementWorker> logger)
        { _scopes = scopes; _logger = logger; }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Chờ app khởi động xong (seed, index) rồi mới chạy
            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); } catch (OperationCanceledException) { return; }

            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync();
                try { await Task.Delay(TimeSpan.FromHours(1), stoppingToken); } catch (OperationCanceledException) { return; }
            }
        }

        public async Task RunOnceAsync()
        {
            using var scope = _scopes.CreateScope();
            var sp = scope.ServiceProvider;
            await Safe("sự kiện", () => SendDueEventsAsync(sp));
            await Safe("nhắc lịch chăm sóc", () => SendCareRemindersAsync(sp));
            await Safe("sinh nhật thú cưng", () => SendBirthdaysAsync(sp));
            await Safe("cảnh báo yêu thích", () => SendWishlistAlertsAsync(sp));
        }

        private async Task Safe(string name, Func<Task> job)
        {
            try { await job(); }
            catch (Exception ex) { _logger.LogError(ex, "Việc nền '{Job}' lỗi", name); }
        }

        private static async Task SendDueEventsAsync(IServiceProvider sp)
        {
            var events = sp.GetRequiredService<IEventRepo>();
            var engagement = sp.GetRequiredService<IEngagementService>();
            foreach (var ev in await events.GetDueForNotificationAsync(DateTime.UtcNow))
                await engagement.BroadcastEventAsync(ev);
        }

        private static async Task SendCareRemindersAsync(IServiceProvider sp)
        {
            var repo = sp.GetRequiredService<ICareFollowupRepo>();
            var engagement = sp.GetRequiredService<IEngagementService>();
            var due = await repo.GetNeedReminderAsync(DateTime.UtcNow.Date.AddDays(ReminderDaysAhead));
            foreach (var item in due)
            {
                await engagement.SendCareReminderAsync(item, alsoEmail: true);
                item.Status = "REMINDED";
                item.RemindedAt = DateTime.UtcNow;
                await repo.UpdateAsync(item);
            }
        }

        private static async Task SendBirthdaysAsync(IServiceProvider sp)
        {
            var now = PetCareRules.Now();
            if (now.Hour < 7) return; // chúc vào buổi sáng, không gửi lúc nửa đêm

            var db = sp.GetRequiredService<MongoContext>();
            var loyalty = sp.GetRequiredService<ILoyaltyRepo>();
            var engagement = sp.GetRequiredService<IEngagementService>();
            var notifications = sp.GetRequiredService<INotificationService>();
            var users = sp.GetRequiredService<IUserRepo>();

            var pets = await db.Database.GetCollection<BsonDocument>("pet_profiles")
                .Find(Builders<BsonDocument>.Filter.Regex("birthDate", new BsonRegularExpression($"-{now:MM-dd}$")))
                .ToListAsync();
            var realUsers = (await users.GetCustomerIdsAsync()).ToHashSet();

            foreach (var pet in pets)
            {
                var ownerId = pet.GetValue("ownerId", "").ToString()!;
                var petId = pet.GetValue("_id", "").ToString()!;
                if (!realUsers.Contains(ownerId)) continue; // bỏ qua hồ sơ mẫu
                if (!await loyalty.TryMarkBirthdayAsync(petId, now.Year)) continue;

                var name = pet.GetValue("name", "bé").ToString()!;
                var code = await engagement.CreatePersonalCouponAsync(ownerId, "BDAY", $"Quà sinh nhật {name}", true, 10, 50000, 0, 14);
                await notifications.CreateNotificationAsync(ownerId, $"🎂 Chúc mừng sinh nhật {name}!",
                    $"Hôm nay là sinh nhật của {name}. Nhân's Pet Haven tặng bạn voucher giảm 10% (tối đa 50.000đ): {code}, dùng trong 14 ngày.",
                    "PROMOTION", "/voucher");
            }
        }

        private static async Task SendWishlistAlertsAsync(IServiceProvider sp)
        {
            var db = sp.GetRequiredService<MongoContext>();
            var wishlist = sp.GetRequiredService<IWishlistRepo>();
            var notifications = sp.GetRequiredService<INotificationService>();

            var all = await wishlist.GetAllAsync();
            if (all.Count == 0) return;

            var ids = all.Select(w => w.ProductId).Distinct().ToList();
            var values = new List<BsonValue>();
            foreach (var id in ids) { values.Add(id); if (ObjectId.TryParse(id, out var oid)) values.Add(oid); }

            var docs = await db.Database.GetCollection<BsonDocument>("products")
                .Find(Builders<BsonDocument>.Filter.In("_id", values))
                .Project(Builders<BsonDocument>.Projection.Include("name").Include("base_price").Include("quantity").Include("status"))
                .ToListAsync();
            var products = docs.ToDictionary(d => d["_id"].ToString()!);

            foreach (var w in all)
            {
                if (!products.TryGetValue(w.ProductId, out var p)) continue;
                var name = p.GetValue("name", "Sản phẩm").ToString()!;
                var price = p.GetValue("base_price", 0).ToDecimal();
                var qty = p.GetValue("quantity", 0).ToInt32();
                var link = $"/product/{w.ProductId}";

                var newPriceAtAdd = w.PriceAtAdd;
                var lowAlerted = w.LowStockAlerted;

                if (w.PriceAtAdd > 0 && price > 0 && price < w.PriceAtAdd)
                {
                    await notifications.CreateNotificationAsync(w.UserId, "💸 Sản phẩm yêu thích đang giảm giá",
                        $"{name} giảm từ {w.PriceAtAdd:N0}đ xuống {price:N0}đ.", "PROMOTION", link);
                    newPriceAtAdd = price; // lần sau chỉ báo khi giảm thêm
                }
                else if (price > w.PriceAtAdd) newPriceAtAdd = price;

                if (qty > 0 && qty <= LowStockThreshold && !w.LowStockAlerted)
                {
                    await notifications.CreateNotificationAsync(w.UserId, "⏰ Sản phẩm yêu thích sắp hết hàng",
                        $"{name} chỉ còn {qty} sản phẩm.", "PROMOTION", link);
                    lowAlerted = true;
                }
                else if (qty > LowStockThreshold) lowAlerted = false; // nhập thêm hàng thì cho phép báo lại sau

                if (newPriceAtAdd != w.PriceAtAdd || lowAlerted != w.LowStockAlerted)
                    await wishlist.UpdateAlertStateAsync(w.Id, newPriceAtAdd, lowAlerted);
            }
        }
    }
}
