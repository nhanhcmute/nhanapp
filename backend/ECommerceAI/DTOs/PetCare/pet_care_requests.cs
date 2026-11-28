using System.ComponentModel.DataAnnotations;

namespace ECommerceAI.DTOs.PetCare
{
    public class OwnerRequest
    {
        // Để trống = khách chưa đăng nhập, được xem dữ liệu mẫu
        public string? OwnerId { get; set; }
    }

    public class ArticleRequest
    {
        [Required]
        public string Id { get; set; } = string.Empty;
    }

    public class SavePetRequest
    {
        [Required]
        public string OwnerId { get; set; } = string.Empty;

        // Có Id = cập nhật, không có = thêm mới
        public string? Id { get; set; }

        [Required, StringLength(60)]
        public string Name { get; set; } = string.Empty;

        [Required, RegularExpression("dog|cat|other")]
        public string Species { get; set; } = "dog";

        // Để trống = "Chưa xác định"
        [StringLength(80)]
        public string? Breed { get; set; }

        [Required, RegularExpression("male|female")]
        public string Sex { get; set; } = "male";

        [RegularExpression(@"\d{4}-\d{2}-\d{2}")]
        public string? BirthDate { get; set; }

        [Range(0, 200)]
        public double Weight { get; set; }
    }

    public class AddVisitRequest
    {
        [Required]
        public string OwnerId { get; set; } = string.Empty;

        [Required]
        public string PetId { get; set; } = string.Empty;

        [Required, RegularExpression(@"\d{4}-\d{2}-\d{2}")]
        public string Date { get; set; } = string.Empty;

        [Required, StringLength(1000)]
        public string Detail { get; set; } = string.Empty;
    }

    public class AddCareItemRequest
    {
        [Required]
        public string OwnerId { get; set; } = string.Empty;

        [Required]
        public string PetId { get; set; } = string.Empty;

        [Required, StringLength(120)]
        public string Name { get; set; } = string.Empty;

        [Required, RegularExpression(@"\d{4}-\d{2}-\d{2}")]
        public string Date { get; set; } = string.Empty;

        [Required, RegularExpression("done|upcoming")]
        public string Status { get; set; } = "done";

        // Ngày nhắc lại (chỉ dùng khi Status = done)
        [RegularExpression(@"\d{4}-\d{2}-\d{2}")]
        public string? NextDate { get; set; }
    }

    /// <summary>Thao tác trên một bản ghi của chủ nuôi (hoàn thành mốc chăm sóc, hủy lịch hẹn)</summary>
    public class OwnedItemRequest
    {
        [Required]
        public string OwnerId { get; set; } = string.Empty;

        [Required]
        public string Id { get; set; } = string.Empty;
    }

    public class BookedSlotsRequest
    {
        [Required]
        public string DoctorId { get; set; } = string.Empty;

        [Required, RegularExpression(@"\d{4}-\d{2}-\d{2}")]
        public string Date { get; set; } = string.Empty;
    }

    public class CreateAppointmentRequest
    {
        [Required]
        public string OwnerId { get; set; } = string.Empty;

        [Required]
        public string PetId { get; set; } = string.Empty;

        [Required]
        public string DoctorId { get; set; } = string.Empty;

        [Required, RegularExpression(@"\d{4}-\d{2}-\d{2}")]
        public string Date { get; set; } = string.Empty;

        [Required, RegularExpression(@"\d{2}:\d{2}")]
        public string Time { get; set; } = string.Empty;

        [Required, StringLength(1000)]
        public string Reason { get; set; } = string.Empty;
    }

    public class UpdateCaseRequest
    {
        [Required]
        public string Id { get; set; } = string.Empty;

        [Required, RegularExpression("pending|processing|done")]
        public string State { get; set; } = string.Empty;
    }
}
