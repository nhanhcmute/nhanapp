using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ECommerceAI.DTOs.VetAi;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Services.Implementations
{
    /// <summary>
    /// Gọi Groq (API tương thích OpenAI Chat Completions) cho trợ lý thú y.
    /// Cấu hình: Groq:ApiKey (bắt buộc - đặt bằng user-secrets hoặc biến môi trường Groq__ApiKey),
    /// Groq:Model (mặc định qwen/qwen3.8-27b), Groq:BaseUrl.
    /// </summary>
    public class GroqVetAiService : IVetAiService
    {
        private const int MaxHistoryMessages = 12;
        private const int MaxMessageLength = 1500;

        // Dấu hiệu cấp cứu được kiểm tra ở server trước khi gọi AI - không phụ thuộc vào câu trả lời của mô hình.
        private static readonly Regex EmergencyPattern = new(
            @"khó thở|không thở|co giật|bất tỉnh|ngất|chảy máu nhiều|ngộ độc|độc chất|ăn phải thuốc|" +
            @"kho tho|khong tho|co giat|bat tinh|\bngat\b|chay mau nhieu|ngo doc|doc chat|bí tiểu|không đi tiểu được|không tiểu được|" +
            @"can'?t breathe|not breathing|trouble breathing|seizure|convuls|unconscious|collaps|heavy bleeding|poison|toxic",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex ThinkBlock = new(@"<think>[\s\S]*?</think>", RegexOptions.Compiled);

        private readonly HttpClient _http;
        private readonly IConfiguration _configuration;
        private readonly ILogger<GroqVetAiService> _logger;

        public GroqVetAiService(HttpClient http, IConfiguration configuration, ILogger<GroqVetAiService> logger)
        {
            _http = http;
            _configuration = configuration;
            _logger = logger;
        }

        public static bool IsEmergency(string text) => EmergencyPattern.IsMatch(text);

        public static string EmergencyReply(string lang, string petName) => lang == "en"
            ? $"🚨 SIGNS THAT NEED EMERGENCY CARE\n\nWhat you describe may need a veterinarian right away. Take {petName} to the nearest emergency vet clinic or call them directly.\n\nDon't wait on this chat to decide, and don't give your pet any medication yourself."
            : $"🚨 DẤU HIỆU CẦN HỖ TRỢ KHẨN CẤP\n\nNhững biểu hiện bạn mô tả có thể cần được bác sĩ thú y xử lý ngay. Hãy đưa {petName} đến cơ sở thú y cấp cứu gần nhất hoặc gọi trực tiếp cho họ.\n\nĐừng chờ cuộc trò chuyện này để quyết định đi khám, và không tự dùng thuốc cho bé.";

        public async Task<VetAiChatResponse> ChatAsync(VetAiChatRequest request, CancellationToken cancellationToken = default)
        {
            var lang = request.Lang == "en" ? "en" : "vi";
            var petName = string.IsNullOrWhiteSpace(request.Pet?.Name) ? (lang == "en" ? "your pet" : "bé") : request.Pet!.Name!;
            var lastUser = request.Messages.LastOrDefault(m => m.Role == "user")?.Content ?? string.Empty;

            if (IsEmergency(lastUser))
            {
                return new VetAiChatResponse { Reply = EmergencyReply(lang, petName), Emergency = true };
            }

            var apiKey = _configuration["Groq:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException("Chưa cấu hình Groq:ApiKey");
            }

            var messages = new List<object> { new { role = "system", content = BuildSystemPrompt(request, lang) } };
            messages.AddRange(request.Messages
                .Where(m => (m.Role == "user" || m.Role == "assistant") && !string.IsNullOrWhiteSpace(m.Content))
                .TakeLast(MaxHistoryMessages)
                .Select(m => new
                {
                    role = m.Role,
                    content = m.Content.Length > MaxMessageLength ? m.Content[..MaxMessageLength] : m.Content,
                }));

            var baseUrl = (_configuration["Groq:BaseUrl"] ?? "https://api.groq.com/openai/v1").TrimEnd('/');
            var model = _configuration["Groq:Model"] ?? "qwen/qwen3.8-27b";

            async Task<(HttpStatusCode Status, string Json)> CallAsync(bool jsonMode)
            {
                object body = jsonMode
                    ? new { model, messages, temperature = 0.2, max_tokens = 1100, response_format = new { type = "json_object" } }
                    : new { model, messages, temperature = 0.2, max_tokens = 1100 };
                using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/chat/completions")
                {
                    Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
                };
                httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                using var res = await _http.SendAsync(httpRequest, cancellationToken);
                return (res.StatusCode, await res.Content.ReadAsStringAsync(cancellationToken));
            }

            var (status, json) = await CallAsync(true);
            // Một số mô hình không hỗ trợ chế độ JSON: thử lại không ép JSON, prompt vẫn yêu cầu JSON
            if (status == HttpStatusCode.BadRequest) (status, json) = await CallAsync(false);
            if ((int)status < 200 || (int)status > 299)
            {
                _logger.LogWarning("Groq trả về {Status}: {Body}", (int)status, json.Length > 500 ? json[..500] : json);
                throw new HttpRequestException($"Groq error {(int)status}", null, status);
            }

            using var doc = JsonDocument.Parse(json);
            var content = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? string.Empty;
            content = ThinkBlock.Replace(content, string.Empty).Trim();

            return BuildResponse(content, request, lang, petName);
        }

        private static readonly string[] UrgencyOrder = { "home", "monitor", "vet_soon", "emergency" };
        private static int Rank(string? u) => Math.Max(0, Array.IndexOf(UrgencyOrder, u ?? string.Empty));

        // Triệu chứng nên đi khám sớm dù AI nói nhẹ hơn (mã do frontend gửi, không phụ thuộc ngôn ngữ)
        private static readonly HashSet<string> VetSoonSymptoms = new(StringComparer.OrdinalIgnoreCase)
        {
            "vomiting", "diarrhea", "lethargy", "noAppetite", "fever", "urinary", "limping", "eyes", "skin",
        };

        /// <summary>
        /// Chuyển câu trả lời của mô hình thành kết quả có cấu trúc, rồi áp luật an toàn của server:
        /// mô hình chỉ được NÂNG mức khẩn, không bao giờ bị luật hạ xuống; và độ chắc chắn bị hạ khi thiếu dữ kiện.
        /// </summary>
        public static VetAiChatResponse BuildResponse(string content, VetAiChatRequest request, string lang, string petName)
        {
            var parsed = TryParse(content);
            var response = new VetAiChatResponse();

            if (parsed == null)
            {
                // Mô hình không trả JSON: giữ nguyên văn nhưng không đưa ra mức khẩn/độ chắc chắn giả
                response.Reply = content;
                response.Confidence = "low";
                return response;
            }

            var urgency = UrgencyOrder.Contains(parsed.Urgency) ? parsed.Urgency : "monitor";

            // --- Luật an toàn (chỉ nâng) ---
            string? reason = null;
            void Raise(string to, string why)
            {
                if (Rank(to) > Rank(urgency)) { urgency = to; reason = why; }
            }

            var months = request.AgeMonths;
            var symptoms = request.SymptomCodes ?? new List<string>();
            var duration = request.DurationCode;
            var hasSymptom = symptoms.Any(VetSoonSymptoms.Contains);

            if (duration is "d4to7" or "gt1w" && hasSymptom)
                Raise("vet_soon", lang == "en" ? "Symptoms have lasted several days" : "Triệu chứng đã kéo dài nhiều ngày");
            if (months is > 0 and < 6 && hasSymptom)
                Raise("vet_soon", lang == "en" ? "Very young pets can get worse quickly" : "Thú cưng còn nhỏ (dưới 6 tháng) có thể xấu đi rất nhanh");
            if (symptoms.Count(VetSoonSymptoms.Contains) >= 3)
                Raise("vet_soon", lang == "en" ? "Several symptoms at the same time" : "Nhiều triệu chứng cùng lúc");

            // --- Độ chắc chắn: không để AI tự tin khi thiếu dữ kiện ---
            var confidence = new[] { "low", "medium", "high" }.Contains(parsed.Confidence) ? parsed.Confidence! : "low";
            var missing = 0;
            if (string.IsNullOrWhiteSpace(duration) && string.IsNullOrWhiteSpace(request.Duration)) missing++;
            if (request.Pet == null || string.IsNullOrWhiteSpace(request.Pet.Species)) missing++;
            if (months == null && string.IsNullOrWhiteSpace(request.Pet?.Age)) missing++;
            if (missing >= 2) confidence = "low";
            else if (missing == 1 && confidence == "high") confidence = "medium";
            if (parsed.Questions.Count >= 2 && confidence == "high") confidence = "medium";

            response.Urgency = urgency;
            response.Confidence = confidence;
            response.EscalationReason = reason;
            response.Emergency = urgency == "emergency";
            response.Questions = parsed.Questions.Take(3).ToList();
            response.Reply = Compose(parsed, urgency, confidence, reason, lang, petName);
            return response;
        }

        private sealed class ParsedAnswer
        {
            public string Urgency = "monitor";
            public string? Confidence;
            public string Summary = string.Empty;
            public List<string> Causes = new();
            public List<string> HomeCare = new();
            public List<string> WatchFor = new();
            public List<string> Questions = new();
        }

        private static ParsedAnswer? TryParse(string content)
        {
            var start = content.IndexOf('{');
            var end = content.LastIndexOf('}');
            if (start < 0 || end <= start) return null;
            try
            {
                using var doc = JsonDocument.Parse(content[start..(end + 1)]);
                var root = doc.RootElement;
                static List<string> Strings(JsonElement root, string name) =>
                    root.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Array
                        ? el.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!.Trim()).Where(x => x.Length > 0).Take(6).ToList()
                        : new List<string>();
                static string Str(JsonElement root, string name) =>
                    root.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString()!.Trim() : string.Empty;

                var result = new ParsedAnswer
                {
                    Urgency = Str(root, "urgency").ToLowerInvariant(),
                    Confidence = Str(root, "confidence").ToLowerInvariant(),
                    Summary = Str(root, "summary"),
                    Causes = Strings(root, "possible_causes"),
                    HomeCare = Strings(root, "home_care"),
                    WatchFor = Strings(root, "watch_for"),
                    Questions = Strings(root, "questions"),
                };
                return result.Summary.Length == 0 && result.HomeCare.Count == 0 && result.Questions.Count == 0 ? null : result;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static string Compose(ParsedAnswer a, string urgency, string confidence, string? reason, string lang, string petName)
        {
            var en = lang == "en";
            var sb = new StringBuilder();
            if (urgency == "emergency") sb.AppendLine(EmergencyReply(lang, petName)).AppendLine();
            if (a.Summary.Length > 0) sb.AppendLine(a.Summary).AppendLine();
            if (reason != null) sb.AppendLine((en ? "⚠️ Raised to a safer level: " : "⚠️ Đã nâng lên mức an toàn hơn: ") + reason).AppendLine();

            void Section(string title, List<string> items)
            {
                if (items.Count == 0) return;
                sb.AppendLine($"**{title}**");
                foreach (var i in items) sb.AppendLine($"• {i}");
                sb.AppendLine();
            }
            Section(en ? "Possible causes (not a diagnosis)" : "Có thể do (chưa phải chẩn đoán)", a.Causes);
            Section(en ? "What you can do at home" : "Có thể làm tại nhà", a.HomeCare);
            Section(en ? "See a vet right away if" : "Đi khám ngay nếu thấy", a.WatchFor);
            Section(en ? "To be more accurate, please tell me" : "Để mình tư vấn chính xác hơn, bạn cho mình biết thêm", a.Questions);
            return sb.ToString().Trim();
        }

        private static string BuildSystemPrompt(VetAiChatRequest request, string lang)
        {
            var pet = request.Pet;
            var context = new StringBuilder();
            if (pet != null)
            {
                context.AppendLine($"- Tên: {pet.Name}; loài: {pet.Species}; giống: {pet.Breed}; giới tính: {pet.Sex}; tuổi: {pet.Age}; cân nặng: {(pet.Weight is > 0 ? $"{pet.Weight} kg" : "chưa rõ")}");
            }
            if (!string.IsNullOrWhiteSpace(request.Duration)) context.AppendLine($"- Thời gian triệu chứng: {request.Duration}");
            if (request.Symptoms is { Count: > 0 }) context.AppendLine($"- Nhóm triệu chứng người dùng chọn: {string.Join(", ", request.Symptoms)}");

            var language = lang == "en"
                ? "Reply only in English."
                : "Chỉ trả lời bằng tiếng Việt có dấu, chuẩn chính tả. Không chèn từ tiếng Trung, tiếng Anh hay ngôn ngữ khác.";

            return $@"Bạn là PetCare AI - trợ lý sàng lọc sức khỏe thú cưng trên website cửa hàng thú cưng Nhân's Pet Haven.

Nguyên tắc bắt buộc:
- Không chẩn đoán bệnh chắc chắn, không kê đơn, không nêu tên thuốc hay liều lượng. Chỉ nêu khả năng, hướng dẫn theo dõi và chăm sóc an toàn tại nhà.
- Không khuyên dùng thuốc của người. Không trả lời chủ đề không liên quan đến thú cưng - lịch sự từ chối.
- Thiếu thông tin quan trọng (tuổi, thời gian, mức độ, triệu chứng kèm theo) thì hỏi lại tối đa 3 câu ngắn trong ""questions"" và đặt ""confidence"" là ""low"". Không đoán bừa.
- Khi phân vân giữa hai mức khẩn, luôn chọn mức cao hơn.
- {language}

CHỈ trả về MỘT đối tượng JSON, không có chữ nào ngoài JSON, đúng cấu trúc:
{{
  ""urgency"": ""home | monitor | vet_soon | emergency"",
  ""confidence"": ""low | medium | high"",
  ""summary"": ""1-2 câu nhận định ngắn"",
  ""possible_causes"": [""tối đa 3 khả năng thường gặp""],
  ""home_care"": [""tối đa 4 việc an toàn có thể làm tại nhà""],
  ""watch_for"": [""dấu hiệu phải đi khám ngay""],
  ""questions"": [""câu hỏi bổ sung, có thể để trống""]
}}
Ý nghĩa urgency: home = theo dõi tại nhà; monitor = theo dõi sát 24-48 giờ; vet_soon = nên đặt lịch khám trong 24 giờ; emergency = cần cấp cứu ngay.

Thông tin thú cưng đang được tư vấn:
{(context.Length > 0 ? context.ToString() : "- Chưa có thông tin")}";
        }
    }
}
