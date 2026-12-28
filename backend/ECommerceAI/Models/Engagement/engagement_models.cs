using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace ECommerceAI.Models.Engagement
{
    // Các model "gắn kết khách hàng": sự kiện, chăm sóc định kỳ, blog, yêu thích, điểm thưởng.

    /// <summary>Sự kiện / khuyến mãi, có thể gắn voucher (coupon) và gửi thông báo cho từng khách</summary>
    [BsonIgnoreExtraElements]
    public class event_model
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = string.Empty;

        [BsonElement("title")] public string Title { get; set; } = string.Empty;
        [BsonElement("summary")] public string Summary { get; set; } = string.Empty;
        [BsonElement("content")] public string Content { get; set; } = string.Empty;

        // data URL đã nén; để trống thì frontend dùng ảnh mặc định
        [BsonElement("banner_image")] public string? BannerImage { get; set; }

        [BsonElement("type")] public string Type { get; set; } = "SALE"; // SALE | VOUCHER | FESTIVAL | CARE
        [BsonElement("audience")] public string Audience { get; set; } = "ALL"; // ALL | DOG | CAT (chủ nuôi chó / mèo)

        [BsonElement("start_date")] public DateTime StartDate { get; set; }
        [BsonElement("end_date")] public DateTime EndDate { get; set; }

        [BsonElement("coupon_code")] public string? CouponCode { get; set; }

        [BsonElement("status")] public string Status { get; set; } = "DRAFT"; // DRAFT | PUBLISHED

        // Đã gửi thông báo cho khách chưa (tránh gửi trùng khi worker chạy lại)
        [BsonElement("notified_at")] public DateTime? NotifiedAt { get; set; }
        [BsonElement("notified_count")] public int NotifiedCount { get; set; }

        [BsonElement("created_at")] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        [BsonElement("updated_at")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Voucher khách đã lưu vào ví</summary>
    [BsonIgnoreExtraElements]
    public class user_coupon_model
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = string.Empty;

        [BsonElement("user_id")] public string UserId { get; set; } = string.Empty;
        [BsonElement("code")] public string Code { get; set; } = string.Empty;
        [BsonElement("claimed_at")] public DateTime ClaimedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Việc chăm sóc định kỳ cho thú cưng của khách (3 tháng, 6 tháng...), do admin quản lý</summary>
    [BsonIgnoreExtraElements]
    public class care_followup_model
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = string.Empty;

        [BsonElement("customer_id")] public string CustomerId { get; set; } = string.Empty;
        // Snapshot để admin xem nhanh, không cần join
        [BsonElement("customer_name")] public string CustomerName { get; set; } = string.Empty;
        [BsonElement("customer_phone")] public string CustomerPhone { get; set; } = string.Empty;

        [BsonElement("pet_name")] public string PetName { get; set; } = string.Empty;
        [BsonElement("species")] public string Species { get; set; } = "dog"; // dog | cat | other
        [BsonElement("breed")] public string Breed { get; set; } = string.Empty;

        // Liên kết sang hồ sơ thú cưng / mốc chăm sóc của khách trong "Thú y thông minh"
        [BsonElement("pet_id")] public string? PetId { get; set; }
        [BsonElement("care_item_id")] public string? CareItemId { get; set; }

        [BsonElement("order_code")] public string? OrderCode { get; set; }
        [BsonElement("purchase_date")] public DateTime PurchaseDate { get; set; }

        [BsonElement("title")] public string Title { get; set; } = string.Empty;
        [BsonElement("interval_months")] public int IntervalMonths { get; set; }
        [BsonElement("due_date")] public DateTime DueDate { get; set; }

        [BsonElement("status")] public string Status { get; set; } = "PENDING"; // PENDING | REMINDED | DONE | SKIPPED
        [BsonElement("reminded_at")] public DateTime? RemindedAt { get; set; }
        [BsonElement("completed_at")] public DateTime? CompletedAt { get; set; }
        [BsonElement("note")] public string Note { get; set; } = string.Empty;

        [BsonElement("created_at")] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    [BsonIgnoreExtraElements]
    public class blog_post_model
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = string.Empty;

        [BsonElement("user_id")] public string UserId { get; set; } = string.Empty;
        [BsonElement("user_name")] public string UserName { get; set; } = string.Empty;
        [BsonElement("caption")] public string Caption { get; set; } = string.Empty;
        [BsonElement("pet_name")] public string? PetName { get; set; }
        [BsonElement("image_ids")] public List<string> ImageIds { get; set; } = new();

        // Đếm sẵn để sắp xếp / hiển thị nhanh; nguồn sự thật là blog_likes, blog_comments
        [BsonElement("like_count")] public int LikeCount { get; set; }
        [BsonElement("comment_count")] public int CommentCount { get; set; }
        [BsonElement("report_count")] public int ReportCount { get; set; }

        [BsonElement("status")] public string Status { get; set; } = "VISIBLE"; // VISIBLE | HIDDEN
        [BsonElement("created_at")] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    [BsonIgnoreExtraElements]
    public class blog_comment_model
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = string.Empty;

        [BsonElement("post_id")] public string PostId { get; set; } = string.Empty;
        [BsonElement("user_id")] public string UserId { get; set; } = string.Empty;
        [BsonElement("user_name")] public string UserName { get; set; } = string.Empty;
        [BsonElement("text")] public string Text { get; set; } = string.Empty;
        [BsonElement("created_at")] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    [BsonIgnoreExtraElements]
    public class blog_like_model
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = string.Empty;

        [BsonElement("post_id")] public string PostId { get; set; } = string.Empty;
        [BsonElement("user_id")] public string UserId { get; set; } = string.Empty;
        [BsonElement("created_at")] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Ảnh blog lưu riêng để API danh sách bài viết không phải mang theo dữ liệu ảnh</summary>
    [BsonIgnoreExtraElements]
    public class blog_image_model
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = string.Empty;

        [BsonElement("data")] public byte[] Data { get; set; } = Array.Empty<byte>();
        [BsonElement("content_type")] public string ContentType { get; set; } = "image/jpeg";
        [BsonElement("user_id")] public string UserId { get; set; } = string.Empty;
        [BsonElement("created_at")] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    [BsonIgnoreExtraElements]
    public class wishlist_item_model
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = string.Empty;

        [BsonElement("user_id")] public string UserId { get; set; } = string.Empty;
        [BsonElement("product_id")] public string ProductId { get; set; } = string.Empty;
        // Giá lúc thêm vào yêu thích, để biết khi nào sản phẩm giảm giá
        [BsonElement("price_at_add")] public decimal PriceAtAdd { get; set; }
        [BsonElement("low_stock_alerted")] public bool LowStockAlerted { get; set; }
        [BsonElement("created_at")] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    [BsonIgnoreExtraElements]
    public class loyalty_account_model
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = string.Empty;

        [BsonElement("user_id")] public string UserId { get; set; } = string.Empty;
        [BsonElement("points")] public int Points { get; set; }           // điểm đang có, đổi quà thì giảm
        [BsonElement("lifetime_points")] public int LifetimePoints { get; set; } // tổng điểm từng kiếm, dùng xếp hạng
    }

    [BsonIgnoreExtraElements]
    public class loyalty_txn_model
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = string.Empty;

        [BsonElement("user_id")] public string UserId { get; set; } = string.Empty;
        [BsonElement("delta")] public int Delta { get; set; }
        [BsonElement("reason")] public string Reason { get; set; } = string.Empty;
        // Khóa chống cộng điểm trùng (vd: "order:DH2024...", "like:<postId>:<userId>"). Unique khi khác rỗng.
        [BsonElement("ref_key")] public string? RefKey { get; set; }
        [BsonElement("created_at")] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Đã chúc mừng sinh nhật bé năm nào (tránh chúc trùng khi worker chạy lại)</summary>
    [BsonIgnoreExtraElements]
    public class pet_birthday_log_model
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string Id { get; set; } = string.Empty;

        [BsonElement("pet_id")] public string PetId { get; set; } = string.Empty;
        [BsonElement("year")] public int Year { get; set; }
    }
}
