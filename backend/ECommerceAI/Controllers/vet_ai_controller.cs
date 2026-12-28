using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using ECommerceAI.DTOs.VetAi;
using ECommerceAI.Services.Interfaces;
using ECommerceAI.Services.Implementations;
using ECommerceAI.DataAccess;
using MongoDB.Bson;
using MongoDB.Driver;

namespace ECommerceAI.Controllers
{
    [ApiController]
    [Route("vetai.ctr")]
    public class vet_ai_controller : ControllerBase
    {
        // Giới hạn số câu hỏi mỗi IP trong 1 giờ để tránh spam làm hết hạn mức API
        private const int MaxRequestsPerHour = 30;

        private readonly IVetAiService _vetAi;
        private readonly IMemoryCache _cache;
        private readonly ILogger<vet_ai_controller> _logger;
        private readonly IMongoCollection<BsonDocument>? _feedback;

        public vet_ai_controller(IVetAiService vetAi, IMemoryCache cache, ILogger<vet_ai_controller> logger, MongoContext? mongo = null)
        {
            _feedback = mongo?.Database.GetCollection<BsonDocument>("vetai_feedback");
            _vetAi = vetAi;
            _cache = cache;
            _logger = logger;
        }

        /// <summary>
        /// Tư vấn sức khỏe thú cưng bằng AI
        /// POST /vetai.ctr/chat
        /// </summary>
        [HttpPost("chat")]
        public async Task<IActionResult> chat([FromBody] VetAiChatRequest request, CancellationToken cancellationToken)
        {
            if (request.Messages.Count == 0 || request.Messages.Last().Role != "user" || string.IsNullOrWhiteSpace(request.Messages.Last().Content))
            {
                return BadRequest(new { status = 400, message = "Thiếu câu hỏi", data = (object?)null });
            }

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var cacheKey = $"vetai:{ip}";
            var count = _cache.GetOrCreate(cacheKey, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
                return 0;
            });
            // Câu hỏi có dấu hiệu cấp cứu được trả lời ngay trên server, không bao giờ bị chặn bởi giới hạn
            var emergency = GroqVetAiService.IsEmergency(request.Messages.Last().Content);
            if (!emergency && count >= MaxRequestsPerHour)
            {
                return StatusCode(429, new { status = 429, message = "Bạn đã hỏi quá nhiều trong 1 giờ, vui lòng thử lại sau.", data = (object?)null });
            }
            if (!emergency) _cache.Set(cacheKey, count + 1, TimeSpan.FromHours(1));

            try
            {
                var result = await _vetAi.ChatAsync(request, cancellationToken);
                return Ok(new { status = 200, message = "Success", data = result });
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return StatusCode(429, new { status = 429, message = "Trợ lý AI đang quá tải, vui lòng thử lại sau ít phút.", data = (object?)null });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error calling vet AI");
                return StatusCode(503, new { status = 503, message = "Trợ lý AI tạm thời không khả dụng.", data = (object?)null });
            }
        }

        /// <summary>
        /// Người dùng đánh giá câu trả lời có hữu ích không - dùng để theo dõi chất lượng gợi ý.
        /// POST /vetai.ctr/feedback
        /// </summary>
        [HttpPost("feedback")]
        public async Task<IActionResult> feedback([FromBody] VetAiFeedbackRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.ReplyId) || request.ReplyId.Length > 64)
                return BadRequest(new { status = 400, message = "Thiếu mã câu trả lời", data = (object?)null });

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var key = $"vetai-fb:{ip}";
            var count = _cache.GetOrCreate(key, e => { e.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1); return 0; });
            if (count >= 60) return StatusCode(429, new { status = 429, message = "Quá nhiều lượt đánh giá", data = (object?)null });
            _cache.Set(key, count + 1, TimeSpan.FromHours(1));

            if (_feedback == null) return StatusCode(503, new { status = 503, message = "Chưa lưu được đánh giá", data = (object?)null });
            var comment = request.Comment?.Trim();
            await _feedback.InsertOneAsync(new BsonDocument
            {
                { "reply_id", request.ReplyId },
                { "helpful", request.Helpful },
                { "urgency", request.Urgency is { Length: > 0 } u ? BsonValue.Create(u.Length > 20 ? u[..20] : u) : BsonNull.Value },
                { "comment", comment is { Length: > 0 } ? (comment.Length > 500 ? comment[..500] : comment) : BsonNull.Value },
                { "created_at", DateTime.UtcNow },
            });
            return Ok(new { status = 200, message = "Cảm ơn bạn đã đánh giá", data = (object?)null });
        }
    }
}
