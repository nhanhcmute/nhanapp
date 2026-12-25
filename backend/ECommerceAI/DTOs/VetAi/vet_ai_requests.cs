namespace ECommerceAI.DTOs.VetAi
{
    public class VetAiChatMessage
    {
        /// <summary>"user" hoặc "assistant"</summary>
        public string Role { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
    }

    public class VetAiPetInfo
    {
        public string? Name { get; set; }
        public string? Species { get; set; }
        public string? Breed { get; set; }
        public string? Sex { get; set; }
        public string? Age { get; set; }
        public double? Weight { get; set; }
    }

    public class VetAiChatRequest
    {
        /// <summary>Lịch sử hội thoại, tin cuối cùng là câu hỏi của người dùng</summary>
        public List<VetAiChatMessage> Messages { get; set; } = new();
        public VetAiPetInfo? Pet { get; set; }
        /// <summary>Thời gian triệu chứng đã xuất hiện (đã dịch sẵn ở frontend)</summary>
        public string? Duration { get; set; }
        /// <summary>Nhóm triệu chứng (đã dịch sẵn ở frontend)</summary>
        public List<string>? Symptoms { get; set; }
        /// <summary>"vi" hoặc "en"</summary>
        public string Lang { get; set; } = "vi";

        /// <summary>Mã khoảng thời gian (lt24h, d1to3, d4to7, gt1w) - server dùng để áp luật an toàn, không phụ thuộc ngôn ngữ</summary>
        public string? DurationCode { get; set; }
        /// <summary>Mã nhóm triệu chứng người dùng chọn</summary>
        public List<string>? SymptomCodes { get; set; }
        /// <summary>Tuổi thú cưng tính bằng tháng (nếu biết)</summary>
        public int? AgeMonths { get; set; }
    }

    public class VetAiChatResponse
    {
        public string Reply { get; set; } = string.Empty;
        /// <summary>true khi phát hiện dấu hiệu cấp cứu - frontend hiển thị dạng cảnh báo đỏ</summary>
        public bool Emergency { get; set; }

        /// <summary>Mức khẩn: home | monitor | vet_soon | emergency. Null khi AI trả lời tự do (không phân loại được).</summary>
        public string? Urgency { get; set; }
        /// <summary>Độ chắc chắn của gợi ý: low | medium | high. Thấp khi thiếu thông tin quan trọng.</summary>
        public string? Confidence { get; set; }
        /// <summary>Lý do server nâng mức khẩn (nếu có) - hiển thị cho người dùng để minh bạch</summary>
        public string? EscalationReason { get; set; }
        public List<string> Questions { get; set; } = new();
        /// <summary>Mã để gửi phản hồi đúng/sai cho câu trả lời này</summary>
        public string ReplyId { get; set; } = Guid.NewGuid().ToString("N");
    }

    public class VetAiFeedbackRequest
    {
        public string ReplyId { get; set; } = string.Empty;
        public bool Helpful { get; set; }
        public string? Urgency { get; set; }
        public string? Comment { get; set; }
    }
}
