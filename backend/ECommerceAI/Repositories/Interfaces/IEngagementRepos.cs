using ECommerceAI.Models.Common;
using ECommerceAI.Models.Engagement;

namespace ECommerceAI.Repositories.Interfaces
{
    public interface IEventRepo
    {
        Task<event_model?> GetByIdAsync(string id);
        Task<List<event_model>> ListAsync(bool publishedOnly);
        Task<event_model> CreateAsync(event_model ev);
        Task<event_model> UpdateAsync(event_model ev);
        Task<bool> DeleteAsync(string id);
        /// <summary>Sự kiện đã xuất bản, đến giờ bắt đầu nhưng chưa gửi thông báo</summary>
        Task<List<event_model>> GetDueForNotificationAsync(DateTime now);
        /// <summary>Đánh dấu đã gửi; trả false nếu nơi khác đã đánh dấu trước (tránh gửi trùng)</summary>
        Task<bool> TryMarkNotifiedAsync(string id, int count);
    }

    public interface ICareFollowupRepo
    {
        Task<care_followup_model?> GetByIdAsync(string id);
        Task<care_followup_model> CreateAsync(care_followup_model item);
        Task CreateManyAsync(IEnumerable<care_followup_model> items);
        Task UpdateAsync(care_followup_model item);
        Task<bool> DeleteAsync(string id);
        /// <param name="view">all | overdue | soon (trong 7 ngày) | done</param>
        Task<PaginationResponse<care_followup_model>> QueryAsync(string view, string? keyword, int page, int pageSize);
        Task<Dictionary<string, long>> GetStatsAsync();
        Task<List<care_followup_model>> GetByCustomerAsync(string customerId);
        /// <summary>Việc PENDING có hạn trong vòng N ngày tới (kể cả quá hạn), cần nhắc khách</summary>
        Task<List<care_followup_model>> GetNeedReminderAsync(DateTime beforeDate);
    }

    public interface IBlogRepo
    {
        Task<blog_post_model?> GetPostAsync(string id);
        Task CreatePostAsync(blog_post_model post);
        Task<PaginationResponse<blog_post_model>> QueryPostsAsync(string sort, string? userId, bool includeHidden, bool onlyReported, int page, int pageSize);
        Task<long> CountPostsSinceAsync(string userId, DateTime since);
        Task DeletePostAsync(string id);
        Task SetPostStatusAsync(string id, string status);
        Task<int> IncrementReportAsync(string id);

        Task<string> SaveImageAsync(blog_image_model image);
        Task<blog_image_model?> GetImageAsync(string id);
        Task DeleteImagesAsync(IEnumerable<string> ids);

        /// <summary>Bật/tắt like. Trả (đang like?, tổng like mới)</summary>
        Task<(bool Liked, int Count)> ToggleLikeAsync(string postId, string userId);
        Task<HashSet<string>> GetLikedPostIdsAsync(string userId, IEnumerable<string> postIds);
        Task<List<blog_comment_model>> GetCommentsAsync(string postId, int limit);
        Task<blog_comment_model?> GetCommentAsync(string id);
        Task AddCommentAsync(blog_comment_model comment);
        Task DeleteCommentAsync(blog_comment_model comment);
        /// <summary>Bài được thích nhiều nhất trong khoảng thời gian</summary>
        Task<List<(blog_post_model Post, int Likes)>> GetTopPostsSinceAsync(DateTime since, int limit);
    }

    public interface IWishlistRepo
    {
        Task<List<wishlist_item_model>> GetByUserAsync(string userId);
        Task<bool> AddAsync(wishlist_item_model item);
        Task<bool> RemoveAsync(string userId, string productId);
        Task<List<wishlist_item_model>> GetAllAsync();
        Task UpdateAlertStateAsync(string id, decimal priceAtAdd, bool lowStockAlerted);
    }

    public interface ILoyaltyRepo
    {
        Task<loyalty_account_model> GetAccountAsync(string userId);
        /// <summary>Cộng/trừ điểm. refKey đã tồn tại thì bỏ qua (trả false). Trừ quá số dư thì trả false.</summary>
        Task<bool> ApplyAsync(string userId, int delta, string reason, string? refKey);
        Task<List<loyalty_txn_model>> GetHistoryAsync(string userId, int limit);
        Task<long> CountTodayAsync(string userId, string reasonPrefix, DateTime sinceUtc);
        Task<bool> TryMarkBirthdayAsync(string petId, int year);
    }
}
