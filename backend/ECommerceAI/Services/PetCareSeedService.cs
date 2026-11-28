using System.Globalization;
using System.Text.Json;
using MongoDB.Driver;
using ECommerceAI.DataAccess;
using ECommerceAI.Models.PetCare;

namespace ECommerceAI.Services
{
    /// <summary>
    /// Nạp dữ liệu ban đầu cho module Thú y thông minh.
    /// Chỉ THÊM document chưa tồn tại (theo Id), không ghi đè dữ liệu đã chỉnh sửa trong DB.
    /// Bác sĩ và bài cẩm nang đọc từ SeedData/*.json.
    /// </summary>
    public class PetCareSeedService
    {
        /// <summary>Chủ nuôi của dữ liệu mẫu - khách chưa đăng nhập xem dữ liệu này</summary>
        public const string DemoOwnerId = "demo";

        private readonly IMongoDatabase _db;
        private readonly ILogger<PetCareSeedService> _logger;

        public PetCareSeedService(MongoContext context, ILogger<PetCareSeedService> logger)
        {
            _db = context.Database;
            _logger = logger;
        }

        public async Task SeedAsync()
        {
            try
            {
                await InsertMissingAsync("vet_doctors", ReadJson<vet_doctor_model>("doctors.json"), d => d.Id);
                await InsertMissingAsync("health_articles", ReadJson<health_article_model>("articles.json"), a => a.Id);
                await SeedDemoDataAsync();
                await SeedDemoCareItemsAsync();
            }
            catch (Exception ex)
            {
                // Không để lỗi nạp dữ liệu làm backend không khởi động được
                _logger.LogError(ex, "Error seeding pet care data");
            }
        }

        private static List<T> ReadJson<T>(string fileName)
        {
            var assembly = typeof(PetCareSeedService).Assembly;
            using var stream = assembly.GetManifestResourceStream($"SeedData.{fileName}")
                ?? throw new InvalidOperationException($"Thiếu file dữ liệu SeedData/{fileName}");
            return JsonSerializer.Deserialize<List<T>>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? new List<T>();
        }

        private async Task InsertMissingAsync<T>(string collectionName, List<T> items, Func<T, string> idOf)
        {
            var collection = _db.GetCollection<T>(collectionName);
            var existing = await collection
                .Find(Builders<T>.Filter.In("_id", items.Select(idOf)))
                .Project(Builders<T>.Projection.Include("_id"))
                .ToListAsync();
            var existingIds = existing.Select(d => d["_id"].AsString).ToHashSet();

            var missing = items.Where(i => !existingIds.Contains(idOf(i))).ToList();
            if (missing.Count == 0) return;

            await collection.InsertManyAsync(missing);
            _logger.LogInformation("Seeded {Count} documents into {Collection}", missing.Count, collectionName);
        }

        // Mốc chăm sóc mẫu. Mốc "dự kiến" đã trôi qua được dời về phía trước
        // để khách không thấy dữ liệu mẫu toàn quá hạn.
        private async Task SeedDemoCareItemsAsync()
        {
            var today = PetCareRules.Now().Date;
            string Day(int offset) => PetCareRules.Format(today.AddDays(offset));
            pet_vaccine_model Item(string id, string petId, int offset, string status, string vi, string en) => new()
            {
                Id = id, OwnerId = DemoOwnerId, PetId = petId, Date = Day(offset), Status = status,
                Name = new localized_text { Vi = vi, En = en },
            };

            var items = new List<pet_vaccine_model>
            {
                Item("demo-v1", "demo-p1", 7, "upcoming", "Vaccine tổng hợp · nhắc lại", "Combination vaccine · booster"),
                Item("demo-v2", "demo-p1", -110, "done", "Vaccine dại", "Rabies vaccine"),
                Item("demo-v3", "demo-p2", -165, "done", "Vaccine tổng hợp", "Combination vaccine"),
                Item("demo-v4", "demo-p2", -150, "done", "Vaccine dại", "Rabies vaccine"),
                Item("demo-v5", "demo-p2", 12, "upcoming", "Tẩy giun định kỳ", "Routine deworming"),
                Item("demo-v6", "demo-p1", 30, "upcoming", "Kiểm tra sức khỏe tổng quát", "General health check"),
            };
            await InsertMissingAsync("pet_vaccines", items, v => v.Id);

            var collection = _db.GetCollection<pet_vaccine_model>("pet_vaccines");
            var todayText = Day(0);
            foreach (var item in items.Where(i => i.Status == "upcoming"))
            {
                var filter = Builders<pet_vaccine_model>.Filter;
                await collection.UpdateOneAsync(
                    filter.Eq(v => v.Id, item.Id) & filter.Eq(v => v.OwnerId, DemoOwnerId) & filter.Lt(v => v.Date, todayText),
                    Builders<pet_vaccine_model>.Update.Set(v => v.Date, item.Date));
            }
        }

        // Dữ liệu mẫu chỉ nạp một lần (khi chưa có thú cưng mẫu nào); ngày tháng tính theo lúc nạp
        private async Task SeedDemoDataAsync()
        {
            var pets = _db.GetCollection<pet_profile_model>("pet_profiles");
            if (await pets.Find(p => p.OwnerId == DemoOwnerId).AnyAsync()) return;

            var today = DateTime.UtcNow.AddHours(7).Date;
            string Day(int offset) => today.AddDays(offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            static localized_text L(string vi, string en) => new() { Vi = vi, En = en };

            var weights = new List<pet_weight_model>();
            void AddWeights(string petId, params double[] values)
            {
                for (var i = 0; i < values.Length; i++)
                {
                    var month = today.AddMonths(i - values.Length + 1);
                    weights.Add(new pet_weight_model
                    {
                        Id = $"{petId}-w{i}", OwnerId = DemoOwnerId, PetId = petId,
                        Year = month.Year, Month = month.Month, Kg = values[i],
                    });
                }
            }
            AddWeights("demo-p1", 4.4, 4.6, 4.8, 5.0, 5.2);
            AddWeights("demo-p2", 3.2, 3.4, 3.5, 3.7, 3.8);
            await InsertMissingAsync("pet_weights", weights, w => w.Id);

            await InsertMissingAsync("pet_visits", new List<pet_visit_model>
            {
                new() { Id = "demo-h1", OwnerId = DemoOwnerId, PetId = "demo-p1", Date = Day(-85), Type = L("Khám tổng quát", "General check-up"), Detail = L("Bác sĩ ghi nhận sức khỏe ổn định.", "The vet noted stable health.") },
                new() { Id = "demo-h2", OwnerId = DemoOwnerId, PetId = "demo-p2", Date = Day(-130), Type = L("Tư vấn dinh dưỡng", "Nutrition consultation"), Detail = L("Điều chỉnh khẩu phần theo cân nặng.", "Adjusted portions based on weight.") },
            }, v => v.Id);

            var now = DateTime.UtcNow;
            await InsertMissingAsync("vet_cases", new List<vet_case_model>
            {
                new() { Id = "demo-c1", PetName = "Milo", Species = "dog", State = "pending", CreatedAt = now.AddHours(-2), Description = L("Bỏ ăn từ sáng, chủ nuôi muốn được tư vấn.", "Not eating since this morning; owner wants advice.") },
                new() { Id = "demo-c2", PetName = "Bông", Species = "cat", State = "pending", CreatedAt = now.AddHours(-1), Description = L("Ngứa tai kéo dài, yêu cầu xem hình ảnh.", "Ongoing ear itching; asked for photos to be reviewed.") },
                new() { Id = "demo-c3", PetName = "Na", Species = "dog", State = "processing", CreatedAt = now.AddDays(-1), Description = L("Theo dõi sau buổi khám định kỳ.", "Follow-up after a routine check-up.") },
                new() { Id = "demo-c4", PetName = "Miu", Species = "cat", State = "done", CreatedAt = now.AddDays(-30), Description = L("Đã hoàn tất tư vấn phòng bệnh.", "Preventive care consultation completed.") },
            }, c => c.Id);

            // Thú cưng nạp sau cùng: nếu giữa chừng bị lỗi, lần khởi động sau sẽ nạp tiếp phần còn thiếu
            await InsertMissingAsync("pet_profiles", new List<pet_profile_model>
            {
                new() { Id = "demo-p1", OwnerId = DemoOwnerId, Name = "Milo", Species = "dog", Breed = localized_text.Same("Poodle"), Sex = "male", Age = 2, Weight = 5.2, CreatedAt = now.AddMinutes(-2) },
                new() { Id = "demo-p2", OwnerId = DemoOwnerId, Name = "Miu", Species = "cat", Breed = L("Mèo Anh lông ngắn", "British Shorthair"), Sex = "female", Age = 1, Weight = 3.8, CreatedAt = now.AddMinutes(-1) },
            }, p => p.Id);
        }
    }
}
