using ECommerceAI.Models.Engagement;
using ECommerceAI.Models.Order;

namespace ECommerceAI.Services.Interfaces
{
    /// <summary>Loài thú cưng khách quan tâm, suy ra từ hồ sơ thú cưng, đơn đã mua, yêu thích</summary>
    public class PetPreference
    {
        public string? PetType { get; set; }              // "Chó" | "Mèo" | null (chưa rõ / cả hai)
        public double DogScore { get; set; }
        public double CatScore { get; set; }
        public List<string> TopCategories { get; set; } = new();
        public string Reason { get; set; } = string.Empty; // "pets" | "orders" | "browsing" | "none"
    }

    public interface IPersonalizationService
    {
        Task<PetPreference> GetPreferenceAsync(string? userId, string? hintPetType);
        /// <summary>Id khách thuộc nhóm đối tượng: ALL | DOG | CAT</summary>
        Task<List<string>> GetAudienceUserIdsAsync(string audience);
    }

    public class LoyaltyReward
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int Cost { get; set; }
        public bool Percent { get; set; }
        public decimal Value { get; set; }
        public decimal MinOrder { get; set; }
        public decimal? MaxDiscount { get; set; }
    }

    public interface ILoyaltyService
    {
        Task AwardOrderAsync(order_model order);
        Task AwardPostAsync(string userId);
        Task AwardLikeReceivedAsync(string ownerId, string postId, string likerId);
        /// <summary>Đổi điểm lấy voucher cá nhân; trả mã voucher hoặc null nếu không đủ điểm</summary>
        Task<string?> RedeemAsync(string userId, string rewardId);
    }

    public interface IEngagementService
    {
        /// <summary>Gửi thông báo sự kiện tới đúng nhóm khách; chỉ gửi một lần cho mỗi sự kiện</summary>
        Task<int> BroadcastEventAsync(event_model ev);
        Task SendCareReminderAsync(care_followup_model item, bool alsoEmail);
        /// <summary>Tạo voucher cá nhân cho một khách</summary>
        Task<string> CreatePersonalCouponAsync(string userId, string prefix, string description, bool percent, decimal value, decimal? maxDiscount, decimal minOrder, int validDays);
    }
}
