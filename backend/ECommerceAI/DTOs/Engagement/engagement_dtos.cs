namespace ECommerceAI.DTOs.Engagement
{
    public class CouponInput
    {
        public string Code { get; set; } = string.Empty;
        public string DiscountType { get; set; } = "PERCENT"; // PERCENT | FIXED
        public decimal DiscountValue { get; set; }
        public decimal MinOrderAmount { get; set; }
        public decimal? MaxDiscountAmount { get; set; }
        public int? UsageLimit { get; set; }
    }

    public class EventUpsertRequest
    {
        public string Title { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string? BannerImage { get; set; }
        public string Type { get; set; } = "SALE";
        public string Audience { get; set; } = "ALL";
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public CouponInput? Coupon { get; set; }
    }

    public class ClaimCouponRequest { public string Code { get; set; } = string.Empty; }
    public class ValidateCouponRequest { public string Code { get; set; } = string.Empty; public decimal Subtotal { get; set; } }

    public class CareFollowupCreateRequest
    {
        public string CustomerId { get; set; } = string.Empty;
        public string PetName { get; set; } = string.Empty;
        public string Species { get; set; } = "dog";
        public string? Breed { get; set; }
        public string? OrderCode { get; set; }
        public DateTime PurchaseDate { get; set; }
        /// <summary>Các mốc chăm sóc theo tháng kể từ ngày mua, ví dụ [3, 6, 12]</summary>
        public List<int> IntervalMonths { get; set; } = new() { 3, 6, 12 };
        public string? Note { get; set; }
    }

    public class CareFollowupUpdateRequest
    {
        public string? Title { get; set; }
        public DateTime? DueDate { get; set; }
        public string? Note { get; set; }
    }

    public class CareCompleteRequest
    {
        public string? Note { get; set; }
        /// <summary>Lặp lại: tạo việc kế tiếp sau N tháng (0/null = không lặp)</summary>
        public int? RepeatMonths { get; set; }
    }

    public class RedeemRequest { public string RewardId { get; set; } = string.Empty; }
    public class WishlistRequest { public string ProductId { get; set; } = string.Empty; }
    public class CommentRequest { public string Text { get; set; } = string.Empty; }
}
