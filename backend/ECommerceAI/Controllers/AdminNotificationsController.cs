using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using ECommerceAI.DataAccess;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Auth;
using ECommerceAI.Services.Implementations;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Controllers
{
    /// <summary>Admin gửi thông báo hàng loạt tới khách (tất cả, chủ chó, chủ mèo) và xem lịch sử đã gửi</summary>
    [ApiController]
    [Authorize(Roles = Roles.Admin)]
    [Route("api/admin/notifications")]
    public class AdminNotificationsController : ControllerBase
    {
        private static readonly string[] Types = { "PROMOTION", "SYSTEM", "PET_CARE", "ORDER_STATUS" };
        private const string Specific = "SPECIFIC"; // admin chọn từng khách theo tên
        private const int MaxSpecific = 200;

        private readonly ICustomerSegmentService _segments;
        private readonly IUserRepo _users;
        private readonly INotificationService _notifications;
        private readonly IMongoCollection<BsonDocument> _log;

        public AdminNotificationsController(ICustomerSegmentService segments, IUserRepo users, INotificationService notifications, MongoContext mongo)
        {
            _segments = segments;
            _users = users;
            _notifications = notifications;
            _log = mongo.Database.GetCollection<BsonDocument>("admin_broadcasts");
        }

        public class SendRequest
        {
            public string Title { get; set; } = string.Empty;
            public string Message { get; set; } = string.Empty;
            public string Type { get; set; } = "PROMOTION";
            public string Audience { get; set; } = "ALL";
            public string? Link { get; set; }
            /// <summary>Chỉ dùng khi Audience = SPECIFIC</summary>
            public List<string>? UserIds { get; set; }
        }

        [HttpGet("audience-count")]
        public async Task<IActionResult> AudienceCount([FromQuery] string audience = "ALL")
        {
            var ids = await _segments.ResolveAsync(audience);
            if (ids == null)
                return BadRequest(new { status = 400, message = "Đối tượng không hợp lệ", data = (object?)null });
            // Vài tên đầu tiên để admin biết nhóm này gồm những ai
            var sample = (await _users.GetByIdsAsync(ids.Take(5))).Select(u => string.IsNullOrWhiteSpace(u.Name) ? u.Username : u.Name).ToList();
            return Ok(new { status = 200, message = "Success", data = new { count = ids.Count, sample } });
        }

        [HttpGet("history")]
        public async Task<IActionResult> History()
        {
            var docs = await _log.Find(FilterDefinition<BsonDocument>.Empty).SortByDescending(d => d["sent_at"]).Limit(50).ToListAsync();
            return Ok(new
            {
                status = 200,
                message = "Success",
                data = docs.Select(d => new
                {
                    id = d["_id"].ToString(),
                    title = d["title"].AsString,
                    message = d["message"].AsString,
                    type = d["type"].AsString,
                    audience = d["audience"].AsString,
                    link = d["link"].IsBsonNull ? null : d["link"].AsString,
                    sentCount = d["sent_count"].ToInt32(),
                    sentAt = d["sent_at"].ToUniversalTime(),
                }),
            });
        }

        [HttpPost("send")]
        public async Task<IActionResult> Send([FromBody] SendRequest r)
        {
            var title = r.Title?.Trim() ?? string.Empty;
            var message = r.Message?.Trim() ?? string.Empty;
            var link = string.IsNullOrWhiteSpace(r.Link) ? null : r.Link.Trim();

            string? error = null;
            if (title.Length is 0 or > 100) error = "Tiêu đề phải từ 1 đến 100 ký tự";
            else if (message.Length is 0 or > 300) error = "Nội dung phải từ 1 đến 300 ký tự";
            else if (!Types.Contains(r.Type)) error = "Loại thông báo không hợp lệ";
            else if (r.Audience != Specific && !CustomerSegmentService.Segments.Contains(r.Audience)) error = "Đối tượng không hợp lệ";
            else if (r.Audience == Specific && (r.UserIds == null || r.UserIds.Count == 0 || r.UserIds.Count > MaxSpecific)) error = $"Hãy chọn từ 1 đến {MaxSpecific} khách";
            // Chỉ cho phép đường dẫn nội bộ, tránh đưa khách tới trang ngoài
            else if (link != null && (!link.StartsWith('/') || link.StartsWith("//") || link.Contains("://") || link.Length > 200))
                error = "Đường dẫn phải là trang nội bộ, ví dụ /events";
            if (error != null) return BadRequest(new { status = 400, message = error, data = (object?)null });

            List<string> ids;
            if (r.Audience == Specific)
            {
                // Chỉ nhận tài khoản có thật và không phải admin, bỏ id lạ do client gửi
                var found = await _users.GetByIdsAsync(r.UserIds!);
                ids = found.Where(u => u.Role != 1 && !string.IsNullOrEmpty(u.Id)).Select(u => u.Id!).ToList();
            }
            else
            {
                ids = (await _segments.ResolveAsync(r.Audience))!;
            }
            if (ids.Count == 0)
                return BadRequest(new { status = 400, message = "Chưa có khách nào thuộc nhóm này", data = (object?)null });

            var sent = await _notifications.BroadcastAsync(ids, title, message, r.Type, link ?? string.Empty);
            await _log.InsertOneAsync(new BsonDocument
            {
                { "title", title }, { "message", message }, { "type", r.Type }, { "audience", r.Audience },
                { "link", link == null ? BsonNull.Value : link }, { "sent_count", sent }, { "sent_by", User.UserId() ?? string.Empty },
                { "sent_at", DateTime.UtcNow },
            });
            return Ok(new { status = 200, message = $"Đã gửi thông báo cho {sent} khách", data = new { sentCount = sent } });
        }
    }
}
