using MongoDB.Driver;
using MongoDB.Bson;
using ECommerceAI.Models.Coupon;
using ECommerceAI.Models.Engagement;
using ECommerceAI.DataAccess;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Repositories;

namespace ECommerceAI.Repositories.Implementations
{
    public class CouponRepo : ICouponRepo
    {
        private readonly IMongoCollection<coupon_model> _coupons;
        private readonly IMongoCollection<order_coupon_model> _orderCoupons;
        private readonly IMongoCollection<user_coupon_model> _wallet;

        public CouponRepo(MongoContext context)
        {
            _coupons = context.Database.GetCollection<coupon_model>("coupons");
            _orderCoupons = context.Database.GetCollection<order_coupon_model>("order_coupons");
            _wallet = context.Database.GetCollection<user_coupon_model>("user_coupons");
        }

        public async Task<coupon_model?> GetByCodeAsync(string code)
        {
            var filter = Builders<coupon_model>.Filter.Eq(c => c.Code, code.ToUpper());
            return await _coupons.Find(filter).FirstOrDefaultAsync();
        }

        public async Task<coupon_model> UpdateAsync(string id, coupon_model coupon)
        {
            coupon.UpdatedAt = DateTime.UtcNow;
            var filter = MongoFilterHelpers.ById<coupon_model>(id);
            await _coupons.ReplaceOneAsync(filter, coupon);
            return coupon;
        }

        public async Task<order_coupon_model> CreateOrderCouponAsync(order_coupon_model orderCoupon)
        {
            await _orderCoupons.InsertOneAsync(orderCoupon);
            return orderCoupon;
        }

        public async Task<coupon_model> CreateAsync(coupon_model coupon)
        {
            coupon.Code = coupon.Code.Trim().ToUpper();
            await _coupons.InsertOneAsync(coupon);
            return coupon;
        }

        public async Task<bool> DeleteAsync(string id)
        {
            var result = await _coupons.DeleteOneAsync(MongoFilterHelpers.ById<coupon_model>(id));
            return result.DeletedCount > 0;
        }

        public async Task<List<coupon_model>> ListAsync() =>
            await _coupons.Find(FilterDefinition<coupon_model>.Empty).SortByDescending(c => c.CreatedAt).ToListAsync();

        public async Task<List<coupon_model>> GetPublicActiveAsync()
        {
            var now = DateTime.UtcNow;
            var f = Builders<coupon_model>.Filter;
            var filter = f.Eq(c => c.Status, "active") & f.Lte(c => c.StartDate, now) & f.Gte(c => c.EndDate, now)
                & (f.Eq(c => c.OwnerUserId, null) | f.Eq(c => c.OwnerUserId, ""));
            var list = await _coupons.Find(filter).SortBy(c => c.EndDate).ToListAsync();
            return list.Where(c => !c.UsageLimit.HasValue || c.UsedCount < c.UsageLimit.Value).ToList();
        }

        public async Task<List<coupon_model>> GetByCodesAsync(IEnumerable<string> codes)
        {
            var upper = codes.Select(c => c.ToUpper()).Distinct().ToList();
            if (upper.Count == 0) return new List<coupon_model>();
            return await _coupons.Find(Builders<coupon_model>.Filter.In(c => c.Code, upper)).ToListAsync();
        }

        public async Task<List<coupon_model>> GetOwnedAsync(string userId) =>
            await _coupons.Find(c => c.OwnerUserId == userId).SortByDescending(c => c.CreatedAt).ToListAsync();

        public async Task<bool> CanUserUseAsync(coupon_model coupon, string? userId)
        {
            if (!string.IsNullOrEmpty(coupon.OwnerUserId) && coupon.OwnerUserId != userId) return false;
            if (string.IsNullOrEmpty(userId)) return string.IsNullOrEmpty(coupon.OwnerUserId);
            if (coupon.PerUserLimit <= 0) return true;
            var used = await _orderCoupons.CountDocumentsAsync(o => o.CouponId == coupon.Id && o.CustomerId == userId);
            return used < coupon.PerUserLimit;
        }

        public async Task<List<user_coupon_model>> GetWalletAsync(string userId) =>
            await _wallet.Find(w => w.UserId == userId).SortByDescending(w => w.ClaimedAt).ToListAsync();

        public async Task<bool> ClaimAsync(string userId, string code)
        {
            code = code.Trim().ToUpper();
            if (await _wallet.CountDocumentsAsync(w => w.UserId == userId && w.Code == code) > 0) return false;
            await _wallet.InsertOneAsync(new user_coupon_model { UserId = userId, Code = code });
            return true;
        }
    }
}

