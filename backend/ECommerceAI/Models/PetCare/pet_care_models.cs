using MongoDB.Bson.Serialization.Attributes;

namespace ECommerceAI.Models.PetCare
{
    // Model của module Thú y thông minh. Id là chuỗi (GUID hoặc mã cố định của dữ liệu mẫu).
    // Field C# được serialize sang JSON dạng camelCase, khớp với frontend.

    /// <summary>Văn bản song ngữ { vi, en }</summary>
    public class localized_text
    {
        [BsonElement("vi")]
        public string Vi { get; set; } = string.Empty;

        [BsonElement("en")]
        public string En { get; set; } = string.Empty;

        public static localized_text Same(string text) => new() { Vi = text, En = text };
    }

    [BsonIgnoreExtraElements]
    public class vet_doctor_model
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        [BsonElement("name")]
        public localized_text Name { get; set; } = new();

        [BsonElement("specialty")]
        public localized_text Specialty { get; set; } = new();

        [BsonElement("rating")]
        public double Rating { get; set; }

        [BsonElement("avatar")]
        public string Avatar { get; set; } = string.Empty;

        [BsonElement("available")]
        public bool Available { get; set; }

        [BsonElement("order")]
        public int Order { get; set; }
    }

    [BsonIgnoreExtraElements]
    public class pet_profile_model
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        [BsonElement("ownerId")]
        public string OwnerId { get; set; } = string.Empty;

        [BsonElement("name")]
        public string Name { get; set; } = string.Empty;

        [BsonElement("species")]
        public string Species { get; set; } = "dog"; // dog | cat | other

        [BsonElement("breed")]
        public localized_text Breed { get; set; } = new();

        [BsonElement("sex")]
        public string Sex { get; set; } = "male"; // male | female

        [BsonElement("birthDate")]
        public string? BirthDate { get; set; } // yyyy-MM-dd; tuổi được tính từ đây

        // Hồ sơ cũ chỉ lưu số tuổi, dùng khi chưa có ngày sinh
        [BsonElement("age")]
        public int? Age { get; set; }

        [BsonElement("weight")]
        public double Weight { get; set; }

        // Tính khi trả về (PetCareRules.CareStatus), không lưu DB
        [BsonIgnore]
        public string CareStatus { get; set; } = "nodata"; // overdue | due | ontrack | nodata

        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Mốc tiêm phòng / chăm sóc dự phòng (đã làm hoặc dự kiến)</summary>
    [BsonIgnoreExtraElements]
    public class pet_vaccine_model
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        [BsonElement("ownerId")]
        public string OwnerId { get; set; } = string.Empty;

        [BsonElement("petId")]
        public string PetId { get; set; } = string.Empty;

        [BsonElement("name")]
        public localized_text Name { get; set; } = new();

        [BsonElement("date")]
        public string Date { get; set; } = string.Empty; // yyyy-MM-dd

        [BsonElement("status")]
        public string Status { get; set; } = "done"; // done | upcoming
    }

    [BsonIgnoreExtraElements]
    public class pet_weight_model
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        [BsonElement("ownerId")]
        public string OwnerId { get; set; } = string.Empty;

        [BsonElement("petId")]
        public string PetId { get; set; } = string.Empty;

        [BsonElement("year")]
        public int Year { get; set; }

        [BsonElement("month")]
        public int Month { get; set; } // 1-12

        [BsonElement("kg")]
        public double Kg { get; set; }
    }

    [BsonIgnoreExtraElements]
    public class pet_visit_model
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        [BsonElement("ownerId")]
        public string OwnerId { get; set; } = string.Empty;

        [BsonElement("petId")]
        public string PetId { get; set; } = string.Empty;

        [BsonElement("date")]
        public string Date { get; set; } = string.Empty; // yyyy-MM-dd

        [BsonElement("type")]
        public localized_text Type { get; set; } = new();

        [BsonElement("detail")]
        public localized_text Detail { get; set; } = new();
    }

    /// <summary>Nhắc lịch - suy ra từ mốc chăm sóc và lịch hẹn, không lưu DB</summary>
    public class pet_reminder_model
    {
        public string Id { get; set; } = string.Empty;
        public string PetId { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty; // yyyy-MM-dd
        public bool Overdue { get; set; }
        public string Tone { get; set; } = "pink"; // pink | green | blue
        public string Icon { get; set; } = "shield"; // shield | calendar
        public localized_text Title { get; set; } = new();
        public localized_text Note { get; set; } = new();
    }

    [BsonIgnoreExtraElements]
    public class vet_appointment_model
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        [BsonElement("ownerId")]
        public string OwnerId { get; set; } = string.Empty;

        [BsonElement("petId")]
        public string PetId { get; set; } = string.Empty;

        [BsonElement("doctorId")]
        public string DoctorId { get; set; } = string.Empty;

        [BsonElement("date")]
        public string Date { get; set; } = string.Empty; // yyyy-MM-dd

        [BsonElement("time")]
        public string Time { get; set; } = string.Empty; // HH:mm

        [BsonElement("reason")]
        public string Reason { get; set; } = string.Empty;

        [BsonElement("mode")]
        public string Mode { get; set; } = "in-clinic";

        [BsonElement("status")]
        public string Status { get; set; } = "pending"; // pending | confirmed | completed | cancelled

        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    [BsonIgnoreExtraElements]
    public class vet_case_model
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        [BsonElement("petName")]
        public string PetName { get; set; } = string.Empty;

        [BsonElement("species")]
        public string Species { get; set; } = "dog";

        [BsonElement("state")]
        public string State { get; set; } = "pending"; // pending | processing | done | cancelled (chủ nuôi hủy lịch)

        [BsonElement("description")]
        public localized_text Description { get; set; } = new();

        [BsonElement("appointmentId")]
        public string? AppointmentId { get; set; }

        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Một mục trong bài cẩm nang: tiêu đề, đoạn văn và/hoặc danh sách gạch đầu dòng</summary>
    public class article_section
    {
        [BsonElement("heading")]
        public localized_text Heading { get; set; } = new();

        [BsonElement("paragraphs")]
        public List<localized_text> Paragraphs { get; set; } = new();

        [BsonElement("bullets")]
        public List<localized_text> Bullets { get; set; } = new();
    }

    [BsonIgnoreExtraElements]
    public class health_article_model
    {
        [BsonId]
        public string Id { get; set; } = string.Empty; // dùng làm đường dẫn: /pet-care/articles/{id}

        [BsonElement("emoji")]
        public string Emoji { get; set; } = string.Empty;

        [BsonElement("gradient")]
        public string Gradient { get; set; } = string.Empty;

        [BsonElement("tag")]
        public localized_text Tag { get; set; } = new();

        [BsonElement("title")]
        public localized_text Title { get; set; } = new();

        [BsonElement("summary")]
        public localized_text Summary { get; set; } = new();

        [BsonElement("intro")]
        public localized_text Intro { get; set; } = new();

        [BsonElement("keyPoints")]
        public List<localized_text> KeyPoints { get; set; } = new();

        [BsonElement("sections")]
        public List<article_section> Sections { get; set; } = new();

        [BsonElement("vetSigns")]
        public List<localized_text> VetSigns { get; set; } = new();

        [BsonElement("readMinutes")]
        public int ReadMinutes { get; set; }

        [BsonElement("order")]
        public int Order { get; set; }
    }
}
