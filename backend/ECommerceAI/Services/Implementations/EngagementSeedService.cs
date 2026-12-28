using System.Reflection;
using System.Text.Json;
using MongoDB.Bson;
using MongoDB.Driver;
using ECommerceAI.DataAccess;
using ECommerceAI.Models.Coupon;
using ECommerceAI.Models.Engagement;
using ECommerceAI.Models.User;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Services.Implementations
{
    /// <summary>
    /// Nạp dữ liệu mẫu cho Sự kiện, Voucher và Cộng đồng để các trang mới không trống khi demo.
    /// Chạy đúng một lần (đánh dấu trong collection app_meta) nên xóa dữ liệu mẫu sẽ không bị nạp lại.
    /// Cố ý KHÔNG tạo: lượt thích/bình luận giả, người dùng giả, lịch chăm sóc cho khách thật, thông báo gửi khách.
    /// </summary>
    public class EngagementSeedService
    {
        private const string Marker = "engagement_seed_v1";

        private readonly MongoContext _mongo;
        private readonly IEventRepo _events;
        private readonly ICouponRepo _coupons;
        private readonly IBlogRepo _blog;
        private readonly IImageCompressionService _images;
        private readonly ILogger<EngagementSeedService> _logger;

        public EngagementSeedService(MongoContext mongo, IEventRepo events, ICouponRepo coupons, IBlogRepo blog,
            IImageCompressionService images, ILogger<EngagementSeedService> logger)
        {
            _mongo = mongo; _events = events; _coupons = coupons; _blog = blog; _images = images; _logger = logger;
        }

        private sealed record Credit(string File, string Kind, string Author, string License, string Source);

        private static byte[]? ReadResource(string name)
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream($"SeedData.blog.{name}");
            if (s == null) return null;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            return ms.ToArray();
        }

        private static List<Credit> LoadCredits()
        {
            var raw = ReadResource("credits.json");
            if (raw == null) return new();
            using var doc = JsonDocument.Parse(raw);
            return doc.RootElement.EnumerateArray().Select(e => new Credit(
                e.GetProperty("file").GetString()!, e.GetProperty("kind").GetString()!,
                e.GetProperty("author").GetString()!, e.GetProperty("license").GetString()!,
                e.GetProperty("source").GetString()!)).ToList();
        }

        public async Task SeedAsync()
        {
            var meta = _mongo.Database.GetCollection<BsonDocument>("app_meta");
            if (await meta.Find(new BsonDocument("_id", Marker)).AnyAsync()) return;

            try
            {
                var banners = LoadCredits();
                await SeedEventsAsync(banners);
                await SeedBlogAsync(banners);
                await meta.InsertOneAsync(new BsonDocument { { "_id", Marker }, { "at", DateTime.UtcNow } });
                _logger.LogInformation("Đã nạp dữ liệu mẫu cho Sự kiện, Voucher và Cộng đồng");
            }
            catch (Exception ex)
            {
                // Dữ liệu mẫu không được làm hỏng việc khởi động; lần chạy sau sẽ thử lại vì chưa đánh dấu
                _logger.LogError(ex, "Không nạp được dữ liệu mẫu cho Sự kiện/Cộng đồng");
            }
        }

        private string? Banner(IEnumerable<Credit> credits, string file)
        {
            if (credits.All(c => c.File != file)) return null;
            var bytes = ReadResource(file);
            if (bytes == null) return null;
            return _images.CompressBase64Image($"data:image/jpeg;base64,{Convert.ToBase64String(bytes)}", 900, 72);
        }

        private async Task SeedEventsAsync(List<Credit> photos)
        {
            var now = DateTime.UtcNow.Date;
            var existing = (await _events.ListAsync(false)).Select(e => e.Title).ToHashSet();

            var items = new[]
            {
                new Seed("Chào hè rực rỡ - Giảm 10% phụ kiện", "Giảm 10% (tối đa 80.000đ) cho đơn từ 200.000đ.",
                    "Hè này tắm mát, dạo phố và vui chơi cùng bé cưng với ưu đãi phụ kiện giảm 10%.\n\n• Áp dụng cho mọi sản phẩm trên cửa hàng\n• Đơn tối thiểu 200.000đ, giảm tối đa 80.000đ\n• Mỗi khách dùng 1 lần\n\nLưu mã vào ví voucher rồi nhập khi thanh toán.",
                    "SALE", "ALL", -1, 30, "02.jpg",
                    new CouponSeed("HE10", "Giảm 10% phụ kiện mùa hè", DiscountType.PERCENT, 10, 200000, 80000, 500)),
                new Seed("Tuần lễ chủ chó - Giảm 50.000đ", "Voucher 50.000đ dành riêng cho chủ nuôi chó, đơn từ 300.000đ.",
                    "Dành riêng cho các bạn đang nuôi chó: thức ăn hạt, xương gặm, dây dắt và đồ chơi đều dùng được voucher.\n\n• Giảm thẳng 50.000đ cho đơn từ 300.000đ\n• Thông báo này chỉ gửi cho khách có chó\n• Số lượng có hạn",
                    "VOUCHER", "DOG", -1, 21, "03.jpg",
                    new CouponSeed("CHUCHO50", "Giảm 50.000đ cho chủ chó", DiscountType.FIXED, 50000, 300000, null, 300)),
                new Seed("Mèo ngoan - Cát vệ sinh giảm 15%", "Giảm 15% (tối đa 60.000đ) cho đơn của chủ mèo.",
                    "Cát vệ sinh, pate và đồ cào móng đang có ưu đãi 15% cho chủ nuôi mèo.\n\n• Giảm 15%, tối đa 60.000đ\n• Đơn tối thiểu 150.000đ\n• Chỉ gửi thông báo cho khách có mèo",
                    "SALE", "CAT", -1, 21, "09.jpg",
                    new CouponSeed("MEO15", "Giảm 15% cho chủ mèo", DiscountType.PERCENT, 15, 150000, 60000, 300)),
                new Seed("Miễn phí ship 30.000đ cho đơn từ 500.000đ", "Voucher hỗ trợ phí vận chuyển cho đơn từ 500.000đ.",
                    "Mua sắm thoải mái hơn với voucher hỗ trợ 30.000đ phí vận chuyển.\n\n• Đơn tối thiểu 500.000đ\n• Mỗi khách dùng 1 lần\n• Áp dụng toàn quốc",
                    "VOUCHER", "ALL", -1, 45, "07.jpg",
                    new CouponSeed("SHIP30", "Hỗ trợ phí ship 30.000đ", DiscountType.FIXED, 30000, 500000, null, 1000)),
                new Seed("Tháng chăm sóc sức khỏe cho bé", "Đặt lịch khám và nhận nhắc lịch tiêm - tẩy giun tự động.",
                    "Trong tháng này, hãy tạo hồ sơ cho bé trong mục Thú y thông minh:\n\n• Đặt lịch khám với bác sĩ thú y trực tuyến\n• Hệ thống nhắc lịch tiêm phòng, tẩy giun định kỳ\n• Hỏi trợ lý PetCare AI khi bé có dấu hiệu lạ\n\nSức khỏe của bé bắt đầu từ việc theo dõi đều đặn.",
                    "CARE", "ALL", -1, 60, "11.jpg", null),
            };

            foreach (var s in items)
            {
                if (existing.Contains(s.Title)) continue;

                string? code = null;
                if (s.Coupon != null)
                {
                    code = s.Coupon.Code;
                    if (await _coupons.GetByCodeAsync(code) == null)
                    {
                        await _coupons.CreateAsync(new coupon_model
                        {
                            Code = code, Description = s.Coupon.Description, DiscountType = s.Coupon.Type,
                            DiscountValue = s.Coupon.Value, MinOrderAmount = s.Coupon.Min, MaxDiscountAmount = s.Coupon.Max,
                            StartDate = now.AddDays(s.StartOffset), EndDate = now.AddDays(s.EndOffset),
                            UsageLimit = s.Coupon.Limit, PerUserLimit = 1, Status = "active",
                        });
                    }
                }

                await _events.CreateAsync(new event_model
                {
                    Title = s.Title, Summary = s.Summary, Content = s.Content, Type = s.Type, Audience = s.Audience,
                    BannerImage = Banner(photos, s.Photo), StartDate = now.AddDays(s.StartOffset), EndDate = now.AddDays(s.EndOffset),
                    CouponCode = code, Status = "PUBLISHED",
                    // Đánh dấu đã gửi để EngagementWorker không phát thông báo hàng loạt tới khách thật khi nạp dữ liệu mẫu
                    NotifiedAt = DateTime.UtcNow, NotifiedCount = 0,
                });
            }

            // Một sự kiện nháp để admin thấy luồng "Xuất bản và gửi thông báo"
            const string draftTitle = "Chào năm mới - Lì xì cho bé cưng";
            if (!existing.Contains(draftTitle))
            {
                await _events.CreateAsync(new event_model
                {
                    Title = draftTitle, Summary = "Sự kiện Tết sắp tới - đang soạn, chưa gửi thông báo.",
                    Content = "Nội dung đang soạn. Bấm Xuất bản để gửi thông báo cho khách.", Type = "FESTIVAL", Audience = "ALL",
                    BannerImage = Banner(photos, "01.jpg"), StartDate = now.AddDays(30), EndDate = now.AddDays(45), Status = "DRAFT",
                });
            }
        }

        private async Task SeedBlogAsync(List<Credit> credits)
        {
            var users = _mongo.Database.GetCollection<user_model>("users");
            var admin = await users.Find(u => u.Role == 1).FirstOrDefaultAsync();
            if (admin?.Id == null) { _logger.LogWarning("Chưa có tài khoản admin nên bỏ qua bài viết mẫu"); return; }

            var captions = new Dictionary<string, (string Text, string Pet)>
            {
                ["01.jpg"] = ("Góc cưng của tuần: bé Corgi con đứng bằng hai chân sau, lè lưỡi đòi quà. Ai chịu nổi độ dễ thương này không? 🐶", "Corgi con"),
                ["02.jpg"] = ("Chó đốm chạy nhặt gậy cực nhanh! Dalmatian cần vận động nhiều, mỗi ngày ít nhất 1 giờ chạy nhảy nhé. 🏃", "Dalmatian"),
                ["03.jpg"] = ("Golden Retriever hiền như bé ngoan của cả nhà. Chải lông 2-3 lần mỗi tuần sẽ giúp bé ít rụng lông hơn. ✨", "Golden Retriever"),
                ["04.jpg"] = ("Hoàng hôn bên sông và chú chó nhìn thẳng vào ống kính. Đôi mắt này nói được nhiều điều hơn lời nói. 🌅", ""),
                ["05.jpg"] = ("Cái ôm siết chặt của cô bé dành cho người bạn bốn chân. Tình bạn giữa người và chó là thứ đẹp nhất. 🤍", ""),
                ["06.jpg"] = ("Beagle có khứu giác cực nhạy, đi dạo là phải cho bé ngửi thoải mái. Đừng kéo dây quá gắt nhé! 🐾", "Beagle"),
                ["07.jpg"] = ("Mèo tam thể nằm phơi nắng giữa phố cổ. Mèo tam thể gần như luôn là mèo cái đó bạn! 😸", "Mèo tam thể"),
                ["08.jpg"] = ("Mèo Bengal con năng động, thích leo trèo. Chuẩn bị cho bé một trụ cào móng thật chắc chắn nhé. 🐱", "Bengal con"),
                ["09.jpg"] = ("Cả đàn mèo Sphynx con xúm xít sưởi ấm cho nhau. Mèo không lông cần giữ ấm và bôi kem dưỡng da thường xuyên. 🧣", "Sphynx"),
                ["10.jpg"] = ("Mèo ngồi giữa tuyết, lông phủ dày giữ ấm tốt. Mùa lạnh nhớ cho bé uống đủ nước nhé. ❄️", ""),
                ["11.jpg"] = ("Mèo nằm dài trên rơm, quá thư giãn để quan tâm tới thế giới. Chúc cả nhà cuối tuần thật chill! 😴", ""),
            };

            // Đăng từ cũ tới mới để bài mới nhất nằm trên cùng, cách nhau vài giờ
            var order = new[] { "11.jpg", "10.jpg", "09.jpg", "08.jpg", "07.jpg", "06.jpg", "05.jpg", "04.jpg", "03.jpg", "02.jpg", "01.jpg" };
            var existing = (await _blog.QueryPostsAsync("new", admin.Id, true, false, 1, 100)).Data.Select(p => p.Caption).ToList();
            var created = DateTime.UtcNow.AddDays(-6);

            foreach (var file in order)
            {
                var credit = credits.FirstOrDefault(c => c.File == file);
                var bytes = ReadResource(file);
                if (credit == null || bytes == null || !captions.TryGetValue(file, out var cap)) continue;

                var processed = BlogImageProcessor.Process(new MemoryStream(bytes));
                if (processed == null) continue;

                var caption = $"{cap.Text}\n\n📷 Ảnh: {credit.Author} / Wikimedia Commons, {credit.License}.";
                if (existing.Any(c => c.StartsWith(cap.Text))) continue;

                var imageId = await _blog.SaveImageAsync(new blog_image_model { Data = processed, ContentType = "image/jpeg", UserId = admin.Id });
                created = created.AddHours(11);
                await _blog.CreatePostAsync(new blog_post_model
                {
                    UserId = admin.Id, UserName = string.IsNullOrWhiteSpace(admin.Name) ? "Nhân's Pet Haven" : admin.Name,
                    Caption = caption, PetName = string.IsNullOrEmpty(cap.Pet) ? null : cap.Pet,
                    ImageIds = new List<string> { imageId }, CreatedAt = created,
                });
            }
        }

        private sealed record CouponSeed(string Code, string Description, DiscountType Type, decimal Value, decimal Min, decimal? Max, int Limit);
        private sealed record Seed(string Title, string Summary, string Content, string Type, string Audience,
            int StartOffset, int EndOffset, string Photo, CouponSeed? Coupon);
    }
}
