using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ECommerceAI.DTOs.Engagement;
using ECommerceAI.Models.Engagement;
using ECommerceAI.Models.PetCare;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Controllers
{
    /// <summary>Quản lý lịch chăm sóc định kỳ (3 tháng, 6 tháng...) cho khách đã mua thú cưng</summary>
    [ApiController]
    [Authorize(Roles = Roles.Admin)]
    [Route("api/admin/care-followups")]
    public class CareFollowupController : ControllerBase
    {
        private readonly ICareFollowupRepo _repo;
        private readonly IUserRepo _users;
        private readonly IPetCareRepo _petCare;
        private readonly IEngagementService _engagement;
        private readonly ILogger<CareFollowupController> _logger;

        public CareFollowupController(ICareFollowupRepo repo, IUserRepo users, IPetCareRepo petCare, IEngagementService engagement, ILogger<CareFollowupController> logger)
        { _repo = repo; _users = users; _petCare = petCare; _engagement = engagement; _logger = logger; }

        private IActionResult Bad(string message) => BadRequest(new { status = 400, message, data = (object?)null });
        private IActionResult NotFoundMsg() => NotFound(new { status = 404, message = "Không tìm thấy mục chăm sóc", data = (object?)null });

        // Gợi ý nội dung chăm sóc theo mốc thời gian
        private static string DefaultTitle(int months, string species)
        {
            var animal = species == "cat" ? "mèo" : species == "dog" ? "chó" : "thú cưng";
            return months switch
            {
                <= 3 => $"Khám sức khỏe & tẩy giun định kỳ ({months} tháng)",
                <= 6 => $"Tiêm nhắc lại & khám tổng quát cho {animal} ({months} tháng)",
                _ => $"Tiêm phòng hằng năm & khám sức khỏe tổng quát ({months} tháng)",
            };
        }

        [HttpGet]
        public async Task<IActionResult> List([FromQuery] string view = "open", [FromQuery] string? keyword = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
            var data = await _repo.QueryAsync(view, keyword, page, pageSize);
            return Ok(new { status = 200, message = "Success", data });
        }

        [HttpGet("stats")]
        public async Task<IActionResult> Stats() =>
            Ok(new { status = 200, message = "Success", data = await _repo.GetStatsAsync() });

        /// <summary>Tìm khách để tạo lịch chăm sóc</summary>
        [HttpGet("customers")]
        public async Task<IActionResult> Customers([FromQuery] string q)
        {
            if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 2)
                return Ok(new { status = 200, message = "Success", data = Array.Empty<object>() });
            var users = await _users.SearchCustomersAsync(q, 10);
            return Ok(new { status = 200, message = "Success", data = users.Select(u => new { id = u.Id, name = u.Name, phone = u.Phone, email = u.Email, username = u.Username }) });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CareFollowupCreateRequest r)
        {
            if (string.IsNullOrWhiteSpace(r.PetName)) return Bad("Vui lòng nhập tên thú cưng");
            if (r.IntervalMonths.Count == 0 || r.IntervalMonths.Count > 12 || r.IntervalMonths.Any(m => m < 1 || m > 120))
                return Bad("Mốc chăm sóc phải từ 1 đến 120 tháng (tối đa 12 mốc)");
            if (r.PurchaseDate > DateTime.UtcNow.AddDays(1)) return Bad("Ngày mua không được ở tương lai");
            var species = new[] { "dog", "cat", "other" }.Contains(r.Species) ? r.Species : "other";

            var customer = string.IsNullOrEmpty(r.CustomerId) ? null : await _users.GetByIdAsync(r.CustomerId);
            if (customer == null) return Bad("Không tìm thấy khách hàng");

            var purchase = r.PurchaseDate.ToUniversalTime().Date;
            var petName = r.PetName.Trim();

            // Đưa bé vào hồ sơ thú cưng của khách để hiện trong "Thú y thông minh"
            var pets = await _petCare.GetPetsAsync(customer.Id!);
            var pet = pets.FirstOrDefault(p => string.Equals(p.Name, petName, StringComparison.OrdinalIgnoreCase));
            if (pet == null)
            {
                pet = new pet_profile_model
                {
                    Id = Guid.NewGuid().ToString("N"), OwnerId = customer.Id!, Name = petName, Species = species,
                    Breed = localized_text.Same(r.Breed?.Trim() ?? string.Empty),
                };
                await _petCare.SavePetAsync(pet);
            }

            var items = new List<care_followup_model>();
            foreach (var months in r.IntervalMonths.Distinct().OrderBy(m => m))
            {
                var due = purchase.AddMonths(months);
                var title = DefaultTitle(months, species);
                var careItem = new pet_vaccine_model
                {
                    Id = Guid.NewGuid().ToString("N"), OwnerId = customer.Id!, PetId = pet.Id,
                    Name = localized_text.Same(title), Date = PetCareRules.Format(due),
                    Status = due.Date < DateTime.UtcNow.Date ? "done" : "upcoming",
                };
                await _petCare.SaveCareItemAsync(careItem);

                // Mốc đã qua (nhập lịch cho đơn cũ) thì đánh dấu xong luôn, không bắt khách làm lại
                var past = due.Date < DateTime.UtcNow.Date;
                items.Add(new care_followup_model
                {
                    CustomerId = customer.Id!, CustomerName = customer.Name, CustomerPhone = customer.Phone,
                    PetName = petName, Species = species, Breed = r.Breed?.Trim() ?? string.Empty,
                    OrderCode = r.OrderCode?.Trim(), PurchaseDate = purchase,
                    PetId = pet.Id, CareItemId = careItem.Id,
                    Title = title, IntervalMonths = months, DueDate = due,
                    Status = past ? "SKIPPED" : "PENDING", Note = r.Note?.Trim() ?? string.Empty,
                });
            }
            await _repo.CreateManyAsync(items);
            return Ok(new { status = 200, message = $"Đã tạo {items.Count} mốc chăm sóc cho {petName}", data = items });
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(string id, [FromBody] CareFollowupUpdateRequest r)
        {
            var item = await _repo.GetByIdAsync(id);
            if (item == null) return NotFoundMsg();
            if (!string.IsNullOrWhiteSpace(r.Title)) item.Title = r.Title.Trim();
            if (r.Note != null) item.Note = r.Note.Trim();
            if (r.DueDate.HasValue)
            {
                item.DueDate = r.DueDate.Value.ToUniversalTime().Date;
                // Đổi hạn thì cho phép nhắc lại
                if (item.Status == "REMINDED") item.Status = "PENDING";
            }
            await _repo.UpdateAsync(item);
            return Ok(new { status = 200, message = "Đã cập nhật", data = item });
        }

        [HttpPost("{id}/remind")]
        public async Task<IActionResult> Remind(string id)
        {
            var item = await _repo.GetByIdAsync(id);
            if (item == null) return NotFoundMsg();
            if (item.Status is "DONE" or "SKIPPED") return Bad("Mục này đã hoàn thành hoặc đã bỏ qua");
            await _engagement.SendCareReminderAsync(item, alsoEmail: true);
            item.Status = "REMINDED";
            item.RemindedAt = DateTime.UtcNow;
            await _repo.UpdateAsync(item);
            return Ok(new { status = 200, message = $"Đã gửi nhắc nhở tới {item.CustomerName}", data = item });
        }

        [HttpPost("{id}/complete")]
        public async Task<IActionResult> Complete(string id, [FromBody] CareCompleteRequest r)
        {
            var item = await _repo.GetByIdAsync(id);
            if (item == null) return NotFoundMsg();
            if (item.Status == "DONE") return Bad("Mục này đã hoàn thành");

            item.Status = "DONE";
            item.CompletedAt = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(r.Note)) item.Note = r.Note.Trim();
            await _repo.UpdateAsync(item);

            // Đồng bộ sang hồ sơ của khách
            if (!string.IsNullOrEmpty(item.CareItemId))
            {
                var careItem = await _petCare.GetCareItemAsync(item.CustomerId, item.CareItemId);
                if (careItem is { Status: "upcoming" })
                {
                    careItem.Status = "done";
                    careItem.Date = PetCareRules.Today();
                    await _petCare.SaveCareItemAsync(careItem);
                }
            }

            care_followup_model? next = null;
            if (r.RepeatMonths is > 0 and <= 60)
            {
                var due = DateTime.UtcNow.Date.AddMonths(r.RepeatMonths.Value);
                var careItem = new pet_vaccine_model
                {
                    Id = Guid.NewGuid().ToString("N"), OwnerId = item.CustomerId, PetId = item.PetId ?? string.Empty,
                    Name = localized_text.Same(item.Title), Date = PetCareRules.Format(due), Status = "upcoming",
                };
                if (!string.IsNullOrEmpty(item.PetId)) await _petCare.SaveCareItemAsync(careItem);
                next = await _repo.CreateAsync(new care_followup_model
                {
                    CustomerId = item.CustomerId, CustomerName = item.CustomerName, CustomerPhone = item.CustomerPhone,
                    PetName = item.PetName, Species = item.Species, Breed = item.Breed, OrderCode = item.OrderCode,
                    PurchaseDate = item.PurchaseDate, PetId = item.PetId, CareItemId = careItem.Id,
                    Title = item.Title, IntervalMonths = r.RepeatMonths.Value, DueDate = due,
                });
            }
            return Ok(new { status = 200, message = next != null ? "Đã hoàn thành và tạo lịch kế tiếp" : "Đã hoàn thành", data = new { item, next } });
        }

        [HttpPost("{id}/skip")]
        public async Task<IActionResult> Skip(string id)
        {
            var item = await _repo.GetByIdAsync(id);
            if (item == null) return NotFoundMsg();
            if (item.Status == "DONE") return Bad("Mục này đã hoàn thành");
            item.Status = "SKIPPED";
            await _repo.UpdateAsync(item);
            return Ok(new { status = 200, message = "Đã bỏ qua", data = item });
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id) =>
            await _repo.DeleteAsync(id)
                ? Ok(new { status = 200, message = "Đã xóa", data = (object?)null })
                : NotFoundMsg();
    }

    /// <summary>Khách xem các mốc chăm sóc của chính mình</summary>
    [ApiController]
    [Authorize]
    [Route("api/care-followups")]
    public class MyCareFollowupController : ControllerBase
    {
        private readonly ICareFollowupRepo _repo;
        public MyCareFollowupController(ICareFollowupRepo repo) { _repo = repo; }

        [HttpGet("mine")]
        public async Task<IActionResult> Mine() =>
            Ok(new { status = 200, message = "Success", data = await _repo.GetByCustomerAsync(User.UserId()!) });
    }
}
