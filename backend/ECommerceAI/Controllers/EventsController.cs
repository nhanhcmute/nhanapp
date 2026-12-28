using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ECommerceAI.DTOs.Engagement;
using ECommerceAI.Models.Coupon;
using ECommerceAI.Models.Engagement;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Controllers
{
    internal static class EventViews
    {
        public static string Phase(event_model e)
        {
            var now = DateTime.UtcNow;
            return now < e.StartDate ? "upcoming" : now > e.EndDate ? "ended" : "ongoing";
        }

        public static object Coupon(coupon_model? c) => c == null ? null! : new
        {
            code = c.Code,
            description = c.Description,
            discountType = c.DiscountType.ToString(),
            discountValue = c.DiscountValue,
            minOrderAmount = c.MinOrderAmount,
            maxDiscountAmount = c.MaxDiscountAmount,
            startDate = c.StartDate,
            endDate = c.EndDate,
            usageLimit = c.UsageLimit,
            usedCount = c.UsedCount,
            status = c.Status,
        };

        public static object View(event_model e, coupon_model? coupon, bool withContent = true) => new
        {
            id = e.Id,
            title = e.Title,
            summary = e.Summary,
            content = withContent ? e.Content : null,
            bannerImage = e.BannerImage,
            type = e.Type,
            audience = e.Audience,
            startDate = e.StartDate,
            endDate = e.EndDate,
            couponCode = e.CouponCode,
            coupon = Coupon(coupon),
            status = e.Status,
            phase = Phase(e),
            notifiedAt = e.NotifiedAt,
            notifiedCount = e.NotifiedCount,
        };
    }

    /// <summary>Sự kiện công khai: ai cũng xem được (khách bấm thông báo sẽ vào /events/{id})</summary>
    [ApiController]
    [Route("api/events")]
    public class EventsController : ControllerBase
    {
        private readonly IEventRepo _events;
        private readonly ICouponRepo _coupons;
        public EventsController(IEventRepo events, ICouponRepo coupons) { _events = events; _coupons = coupons; }

        [HttpGet]
        public async Task<IActionResult> List()
        {
            var list = (await _events.ListAsync(publishedOnly: true))
                // Sự kiện đã kết thúc quá 30 ngày thì không cần hiện nữa
                .Where(e => e.EndDate >= DateTime.UtcNow.AddDays(-30)).ToList();
            var coupons = (await _coupons.GetByCodesAsync(list.Where(e => !string.IsNullOrEmpty(e.CouponCode)).Select(e => e.CouponCode!)))
                .ToDictionary(c => c.Code, c => c);
            var data = list.Select(e => EventViews.View(e, e.CouponCode != null && coupons.TryGetValue(e.CouponCode.ToUpper(), out var c) ? c : null, withContent: false));
            return Ok(new { status = 200, message = "Success", data });
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> Get(string id)
        {
            var ev = await _events.GetByIdAsync(id);
            if (ev == null || (ev.Status != "PUBLISHED" && !User.IsAdmin()))
                return NotFound(new { status = 404, message = "Không tìm thấy sự kiện", data = (object?)null });
            var coupon = string.IsNullOrEmpty(ev.CouponCode) ? null : await _coupons.GetByCodeAsync(ev.CouponCode);
            return Ok(new { status = 200, message = "Success", data = EventViews.View(ev, coupon) });
        }
    }

    [ApiController]
    [Authorize(Roles = Roles.Admin)]
    [Route("api/admin/events")]
    public class AdminEventsController : ControllerBase
    {
        private readonly IEventRepo _events;
        private readonly ICouponRepo _coupons;
        private readonly IEngagementService _engagement;
        private readonly IImageCompressionService _images;
        private readonly ILogger<AdminEventsController> _logger;

        public AdminEventsController(IEventRepo events, ICouponRepo coupons, IEngagementService engagement, IImageCompressionService images, ILogger<AdminEventsController> logger)
        { _events = events; _coupons = coupons; _engagement = engagement; _images = images; _logger = logger; }

        private IActionResult Bad(string message) => BadRequest(new { status = 400, message, data = (object?)null });

        [HttpGet]
        public async Task<IActionResult> List()
        {
            var list = await _events.ListAsync(publishedOnly: false);
            var coupons = (await _coupons.GetByCodesAsync(list.Where(e => !string.IsNullOrEmpty(e.CouponCode)).Select(e => e.CouponCode!)))
                .ToDictionary(c => c.Code, c => c);
            return Ok(new { status = 200, message = "Success", data = list.Select(e => EventViews.View(e, e.CouponCode != null && coupons.TryGetValue(e.CouponCode.ToUpper(), out var c) ? c : null)) });
        }

        private string? Validate(EventUpsertRequest r)
        {
            if (string.IsNullOrWhiteSpace(r.Title)) return "Vui lòng nhập tiêu đề sự kiện";
            if (r.EndDate <= r.StartDate) return "Ngày kết thúc phải sau ngày bắt đầu";
            if (!new[] { "ALL", "DOG", "CAT" }.Contains(r.Audience)) return "Đối tượng không hợp lệ";
            if (!new[] { "SALE", "VOUCHER", "FESTIVAL", "CARE" }.Contains(r.Type)) return "Loại sự kiện không hợp lệ";
            if (r.Coupon != null && !string.IsNullOrWhiteSpace(r.Coupon.Code))
            {
                if (r.Coupon.DiscountValue <= 0) return "Giá trị giảm phải lớn hơn 0";
                if (r.Coupon.DiscountType == "PERCENT" && r.Coupon.DiscountValue > 100) return "Giảm theo % tối đa là 100";
                if (r.Coupon.DiscountType != "PERCENT" && r.Coupon.DiscountType != "FIXED") return "Loại giảm giá không hợp lệ";
            }
            return null;
        }

        private async Task<string?> ApplyCouponAsync(event_model ev, CouponInput? input)
        {
            if (input == null || string.IsNullOrWhiteSpace(input.Code)) return null;
            var code = input.Code.Trim().ToUpper();
            var existing = await _coupons.GetByCodeAsync(code);
            if (existing != null && code != ev.CouponCode?.ToUpper()) return $"Mã voucher {code} đã tồn tại";

            var type = input.DiscountType == "FIXED" ? DiscountType.FIXED : DiscountType.PERCENT;
            if (existing == null)
            {
                await _coupons.CreateAsync(new coupon_model
                {
                    Code = code,
                    Description = ev.Title,
                    DiscountType = type,
                    DiscountValue = input.DiscountValue,
                    MinOrderAmount = input.MinOrderAmount,
                    MaxDiscountAmount = input.MaxDiscountAmount,
                    UsageLimit = input.UsageLimit,
                    StartDate = ev.StartDate,
                    EndDate = ev.EndDate,
                    Status = "active",
                });
            }
            else
            {
                existing.Description = ev.Title;
                existing.DiscountType = type;
                existing.DiscountValue = input.DiscountValue;
                existing.MinOrderAmount = input.MinOrderAmount;
                existing.MaxDiscountAmount = input.MaxDiscountAmount;
                existing.UsageLimit = input.UsageLimit;
                existing.StartDate = ev.StartDate;
                existing.EndDate = ev.EndDate;
                await _coupons.UpdateAsync(existing.Id, existing);
            }
            ev.CouponCode = code;
            return null;
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] EventUpsertRequest r)
        {
            var error = Validate(r);
            if (error != null) return Bad(error);

            var ev = new event_model
            {
                Title = r.Title.Trim(), Summary = r.Summary.Trim(), Content = r.Content,
                BannerImage = _images.CompressBase64Image(r.BannerImage, 1200, 78),
                Type = r.Type, Audience = r.Audience,
                StartDate = r.StartDate.ToUniversalTime(), EndDate = r.EndDate.ToUniversalTime(),
                Status = "DRAFT",
            };
            var couponError = await ApplyCouponAsync(ev, r.Coupon);
            if (couponError != null) return Bad(couponError);

            await _events.CreateAsync(ev);
            return Ok(new { status = 200, message = "Đã tạo sự kiện", data = EventViews.View(ev, null) });
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(string id, [FromBody] EventUpsertRequest r)
        {
            var ev = await _events.GetByIdAsync(id);
            if (ev == null) return NotFound(new { status = 404, message = "Không tìm thấy sự kiện", data = (object?)null });
            var error = Validate(r);
            if (error != null) return Bad(error);

            ev.Title = r.Title.Trim(); ev.Summary = r.Summary.Trim(); ev.Content = r.Content;
            if (!string.IsNullOrEmpty(r.BannerImage) && r.BannerImage != ev.BannerImage)
                ev.BannerImage = _images.CompressBase64Image(r.BannerImage, 1200, 78);
            ev.Type = r.Type;
            // Đã gửi thông báo rồi thì không đổi đối tượng nữa (khách đã nhận theo đối tượng cũ)
            if (ev.NotifiedAt == null) ev.Audience = r.Audience;
            ev.StartDate = r.StartDate.ToUniversalTime(); ev.EndDate = r.EndDate.ToUniversalTime();

            var couponError = await ApplyCouponAsync(ev, r.Coupon);
            if (couponError != null) return Bad(couponError);

            await _events.UpdateAsync(ev);
            return Ok(new { status = 200, message = "Đã cập nhật sự kiện", data = EventViews.View(ev, null) });
        }

        /// <summary>Xuất bản: hiện ra cho khách và gửi thông báo (ngay nếu đã đến giờ bắt đầu, không thì worker gửi đúng giờ)</summary>
        [HttpPost("{id}/publish")]
        public async Task<IActionResult> Publish(string id)
        {
            var ev = await _events.GetByIdAsync(id);
            if (ev == null) return NotFound(new { status = 404, message = "Không tìm thấy sự kiện", data = (object?)null });
            if (ev.EndDate <= DateTime.UtcNow) return Bad("Sự kiện đã kết thúc, hãy đổi ngày trước khi xuất bản");

            ev.Status = "PUBLISHED";
            await _events.UpdateAsync(ev);

            var sent = 0;
            if (ev.NotifiedAt == null && ev.StartDate <= DateTime.UtcNow)
                sent = await _engagement.BroadcastEventAsync(ev);

            var message = ev.NotifiedAt != null && sent == 0 ? "Đã xuất bản (thông báo đã được gửi trước đó)"
                : sent > 0 ? $"Đã xuất bản và gửi thông báo tới {sent} khách"
                : $"Đã xuất bản, thông báo sẽ tự gửi lúc {ev.StartDate.AddHours(7):HH:mm dd/MM/yyyy}";
            var fresh = await _events.GetByIdAsync(id);
            return Ok(new { status = 200, message, data = EventViews.View(fresh!, null) });
        }

        [HttpPost("{id}/unpublish")]
        public async Task<IActionResult> Unpublish(string id)
        {
            var ev = await _events.GetByIdAsync(id);
            if (ev == null) return NotFound(new { status = 404, message = "Không tìm thấy sự kiện", data = (object?)null });
            ev.Status = "DRAFT";
            await _events.UpdateAsync(ev);
            return Ok(new { status = 200, message = "Đã ẩn sự kiện", data = EventViews.View(ev, null) });
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            var ok = await _events.DeleteAsync(id);
            return ok ? Ok(new { status = 200, message = "Đã xóa sự kiện", data = (object?)null })
                      : NotFound(new { status = 404, message = "Không tìm thấy sự kiện", data = (object?)null });
        }

        /// <summary>Toàn bộ voucher (kể cả voucher cá nhân) để admin theo dõi</summary>
        [HttpGet("/api/admin/coupons")]
        public async Task<IActionResult> Coupons()
        {
            var list = await _coupons.ListAsync();
            return Ok(new { status = 200, message = "Success", data = list.Select(c => new
            {
                id = c.Id, code = c.Code, description = c.Description,
                discountType = c.DiscountType.ToString(), discountValue = c.DiscountValue,
                minOrderAmount = c.MinOrderAmount, maxDiscountAmount = c.MaxDiscountAmount,
                startDate = c.StartDate, endDate = c.EndDate, usageLimit = c.UsageLimit, usedCount = c.UsedCount,
                status = c.Status, personal = !string.IsNullOrEmpty(c.OwnerUserId),
            }) });
        }

        [HttpPost("/api/admin/coupons/{id}/status")]
        public async Task<IActionResult> SetCouponStatus(string id, [FromQuery] string status)
        {
            if (status != "active" && status != "inactive") return Bad("Trạng thái không hợp lệ");
            var list = await _coupons.ListAsync();
            var c = list.FirstOrDefault(x => x.Id == id);
            if (c == null) return NotFound(new { status = 404, message = "Không tìm thấy voucher", data = (object?)null });
            c.Status = status;
            await _coupons.UpdateAsync(c.Id, c);
            return Ok(new { status = 200, message = "Đã cập nhật voucher", data = (object?)null });
        }
    }

    /// <summary>Voucher cho khách: xem voucher đang có, lưu vào ví, xem ví của mình</summary>
    [ApiController]
    [Route("api/coupons")]
    public class CouponsController : ControllerBase
    {
        private readonly ICouponRepo _coupons;
        public CouponsController(ICouponRepo coupons) { _coupons = coupons; }

        private static object View(coupon_model c, bool claimed) => new
        {
            code = c.Code,
            description = c.Description,
            discountType = c.DiscountType.ToString(),
            discountValue = c.DiscountValue,
            minOrderAmount = c.MinOrderAmount,
            maxDiscountAmount = c.MaxDiscountAmount,
            startDate = c.StartDate,
            endDate = c.EndDate,
            remaining = c.UsageLimit.HasValue ? Math.Max(0, c.UsageLimit.Value - c.UsedCount) : (int?)null,
            personal = !string.IsNullOrEmpty(c.OwnerUserId),
            claimed,
        };

        [HttpGet("available")]
        public async Task<IActionResult> Available()
        {
            var list = await _coupons.GetPublicActiveAsync();
            var userId = User.UserId();
            var claimed = userId == null ? new HashSet<string>()
                : (await _coupons.GetWalletAsync(userId)).Select(w => w.Code).ToHashSet();
            return Ok(new { status = 200, message = "Success", data = list.Select(c => View(c, claimed.Contains(c.Code))) });
        }

        /// <summary>Ví voucher: voucher đã lưu + voucher cá nhân (sinh nhật, đổi điểm). Chỉ trả voucher còn dùng được.</summary>
        [Authorize]
        [HttpGet("mine")]
        public async Task<IActionResult> Mine()
        {
            var userId = User.UserId()!;
            var wallet = await _coupons.GetWalletAsync(userId);
            var saved = await _coupons.GetByCodesAsync(wallet.Select(w => w.Code));
            var owned = await _coupons.GetOwnedAsync(userId);
            var now = DateTime.UtcNow;

            var all = saved.Concat(owned).GroupBy(c => c.Code).Select(g => g.First()).ToList();
            var result = new List<object>();
            foreach (var c in all)
            {
                var expired = c.EndDate < now || c.Status != "active";
                var exhausted = (c.UsageLimit.HasValue && c.UsedCount >= c.UsageLimit.Value) || !await _coupons.CanUserUseAsync(c, userId);
                if (expired || exhausted) continue;
                result.Add(View(c, true));
            }
            return Ok(new { status = 200, message = "Success", data = result });
        }

        [Authorize]
        [HttpPost("claim")]
        public async Task<IActionResult> Claim([FromBody] ClaimCouponRequest r)
        {
            var coupon = string.IsNullOrWhiteSpace(r.Code) ? null : await _coupons.GetByCodeAsync(r.Code.Trim());
            var now = DateTime.UtcNow;
            if (coupon == null || coupon.Status != "active" || coupon.EndDate < now || !string.IsNullOrEmpty(coupon.OwnerUserId))
                return BadRequest(new { status = 400, message = "Mã voucher không tồn tại hoặc đã hết hạn", data = (object?)null });
            if (coupon.UsageLimit.HasValue && coupon.UsedCount >= coupon.UsageLimit.Value)
                return BadRequest(new { status = 400, message = "Voucher đã hết lượt sử dụng", data = (object?)null });

            var added = await _coupons.ClaimAsync(User.UserId()!, coupon.Code);
            return Ok(new { status = 200, message = added ? "Đã lưu voucher vào ví của bạn" : "Bạn đã lưu voucher này rồi", data = new { alreadyClaimed = !added } });
        }
    }
}
