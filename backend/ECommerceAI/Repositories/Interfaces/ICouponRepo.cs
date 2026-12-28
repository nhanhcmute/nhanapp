using ECommerceAI.Models.Coupon;
using ECommerceAI.Models.Engagement;

namespace ECommerceAI.Repositories.Interfaces
{
    public interface ICouponRepo
    {
        Task<coupon_model?> GetByCodeAsync(string code);
        Task<coupon_model> UpdateAsync(string id, coupon_model coupon);
        Task<order_coupon_model> CreateOrderCouponAsync(order_coupon_model orderCoupon);

        Task<coupon_model> CreateAsync(coupon_model coupon);
        Task<bool> DeleteAsync(string id);
        Task<List<coupon_model>> ListAsync();
        /// <summary>Voucher công khai còn hiệu lực (không tính voucher cá nhân)</summary>
        Task<List<coupon_model>> GetPublicActiveAsync();
        Task<List<coupon_model>> GetByCodesAsync(IEnumerable<string> codes);
        Task<List<coupon_model>> GetOwnedAsync(string userId);

        /// <summary>Voucher cá nhân chỉ chủ sở hữu dùng được; mỗi khách có giới hạn số lần dùng</summary>
        Task<bool> CanUserUseAsync(coupon_model coupon, string? userId);

        Task<List<user_coupon_model>> GetWalletAsync(string userId);
        /// <summary>false nếu khách đã lưu voucher này rồi</summary>
        Task<bool> ClaimAsync(string userId, string code);
    }
}
