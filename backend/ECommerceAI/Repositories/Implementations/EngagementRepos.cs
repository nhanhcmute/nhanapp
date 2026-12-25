using MongoDB.Bson;
using MongoDB.Driver;
using ECommerceAI.DataAccess;
using ECommerceAI.Models.Common;
using ECommerceAI.Models.Engagement;
using ECommerceAI.Repositories.Interfaces;

namespace ECommerceAI.Repositories.Implementations
{
    public class EventRepo : IEventRepo
    {
        private readonly IMongoCollection<event_model> _col;
        public EventRepo(MongoContext c) { _col = c.Database.GetCollection<event_model>("events"); }

        public async Task<event_model?> GetByIdAsync(string id) =>
            await _col.Find(MongoFilterHelpers.ById<event_model>(id)).FirstOrDefaultAsync();

        public async Task<List<event_model>> ListAsync(bool publishedOnly)
        {
            var filter = publishedOnly
                ? Builders<event_model>.Filter.Eq(e => e.Status, "PUBLISHED")
                : Builders<event_model>.Filter.Empty;
            return await _col.Find(filter).SortByDescending(e => e.StartDate).ToListAsync();
        }

        public async Task<event_model> CreateAsync(event_model ev) { await _col.InsertOneAsync(ev); return ev; }

        public async Task<event_model> UpdateAsync(event_model ev)
        {
            ev.UpdatedAt = DateTime.UtcNow;
            await _col.ReplaceOneAsync(MongoFilterHelpers.ById<event_model>(ev.Id), ev);
            return ev;
        }

        public async Task<bool> DeleteAsync(string id) =>
            (await _col.DeleteOneAsync(MongoFilterHelpers.ById<event_model>(id))).DeletedCount > 0;

        public async Task<List<event_model>> GetDueForNotificationAsync(DateTime now) =>
            await _col.Find(e => e.Status == "PUBLISHED" && e.NotifiedAt == null && e.StartDate <= now && e.EndDate >= now).ToListAsync();

        public async Task<bool> TryMarkNotifiedAsync(string id, int count)
        {
            var f = MongoFilterHelpers.ById<event_model>(id) & Builders<event_model>.Filter.Eq(e => e.NotifiedAt, null);
            var u = Builders<event_model>.Update.Set(e => e.NotifiedAt, DateTime.UtcNow).Set(e => e.NotifiedCount, count);
            return (await _col.UpdateOneAsync(f, u)).ModifiedCount > 0;
        }
    }

    public class CareFollowupRepo : ICareFollowupRepo
    {
        private readonly IMongoCollection<care_followup_model> _col;
        public CareFollowupRepo(MongoContext c) { _col = c.Database.GetCollection<care_followup_model>("care_followups"); }

        public async Task<care_followup_model?> GetByIdAsync(string id) =>
            await _col.Find(MongoFilterHelpers.ById<care_followup_model>(id)).FirstOrDefaultAsync();

        public async Task<care_followup_model> CreateAsync(care_followup_model item) { await _col.InsertOneAsync(item); return item; }

        public async Task CreateManyAsync(IEnumerable<care_followup_model> items)
        {
            var list = items.ToList();
            if (list.Count > 0) await _col.InsertManyAsync(list);
        }

        public async Task UpdateAsync(care_followup_model item) =>
            await _col.ReplaceOneAsync(MongoFilterHelpers.ById<care_followup_model>(item.Id), item);

        public async Task<bool> DeleteAsync(string id) =>
            (await _col.DeleteOneAsync(MongoFilterHelpers.ById<care_followup_model>(id))).DeletedCount > 0;

        private static FilterDefinition<care_followup_model> OpenFilter()
        {
            var f = Builders<care_followup_model>.Filter;
            return f.In(x => x.Status, new[] { "PENDING", "REMINDED" });
        }

        public async Task<PaginationResponse<care_followup_model>> QueryAsync(string view, string? keyword, int page, int pageSize)
        {
            var f = Builders<care_followup_model>.Filter;
            var today = DateTime.UtcNow.Date;
            FilterDefinition<care_followup_model> filter = view switch
            {
                "overdue" => OpenFilter() & f.Lt(x => x.DueDate, today),
                "soon" => OpenFilter() & f.Gte(x => x.DueDate, today) & f.Lte(x => x.DueDate, today.AddDays(7)),
                "done" => f.In(x => x.Status, new[] { "DONE", "SKIPPED" }),
                "open" => OpenFilter(),
                _ => f.Empty,
            };
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var rx = new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(keyword.Trim()), "i");
                filter &= f.Regex(x => x.CustomerName, rx) | f.Regex(x => x.PetName, rx) | f.Regex(x => x.CustomerPhone, rx) | f.Regex(x => x.OrderCode, rx);
            }

            var total = await _col.CountDocumentsAsync(filter);
            var data = await _col.Find(filter).SortBy(x => x.DueDate).Skip((page - 1) * pageSize).Limit(pageSize).ToListAsync();
            return new PaginationResponse<care_followup_model>
            {
                Data = data, Page = page, PageSize = pageSize,
                TotalCount = (int)total, TotalPages = (int)Math.Ceiling(total / (double)pageSize),
            };
        }

        public async Task<Dictionary<string, long>> GetStatsAsync()
        {
            var f = Builders<care_followup_model>.Filter;
            var today = DateTime.UtcNow.Date;
            var monthStart = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            return new Dictionary<string, long>
            {
                ["overdue"] = await _col.CountDocumentsAsync(OpenFilter() & f.Lt(x => x.DueDate, today)),
                ["soon"] = await _col.CountDocumentsAsync(OpenFilter() & f.Gte(x => x.DueDate, today) & f.Lte(x => x.DueDate, today.AddDays(7))),
                ["open"] = await _col.CountDocumentsAsync(OpenFilter()),
                ["doneThisMonth"] = await _col.CountDocumentsAsync(f.Eq(x => x.Status, "DONE") & f.Gte(x => x.CompletedAt, monthStart)),
            };
        }

        public async Task<List<care_followup_model>> GetByCustomerAsync(string customerId) =>
            await _col.Find(x => x.CustomerId == customerId).SortBy(x => x.DueDate).ToListAsync();

        public async Task<List<care_followup_model>> GetNeedReminderAsync(DateTime beforeDate) =>
            await _col.Find(x => x.Status == "PENDING" && x.DueDate <= beforeDate).ToListAsync();
    }

    public class BlogRepo : IBlogRepo
    {
        private readonly IMongoCollection<blog_post_model> _posts;
        private readonly IMongoCollection<blog_comment_model> _comments;
        private readonly IMongoCollection<blog_like_model> _likes;
        private readonly IMongoCollection<blog_image_model> _images;

        public BlogRepo(MongoContext c)
        {
            _posts = c.Database.GetCollection<blog_post_model>("blog_posts");
            _comments = c.Database.GetCollection<blog_comment_model>("blog_comments");
            _likes = c.Database.GetCollection<blog_like_model>("blog_likes");
            _images = c.Database.GetCollection<blog_image_model>("blog_images");
        }

        public async Task<blog_post_model?> GetPostAsync(string id) =>
            await _posts.Find(MongoFilterHelpers.ById<blog_post_model>(id)).FirstOrDefaultAsync();

        public async Task CreatePostAsync(blog_post_model post) => await _posts.InsertOneAsync(post);

        public async Task<PaginationResponse<blog_post_model>> QueryPostsAsync(string sort, string? userId, bool includeHidden, bool onlyReported, int page, int pageSize)
        {
            var f = Builders<blog_post_model>.Filter;
            var filter = f.Empty;
            if (!includeHidden) filter &= f.Eq(p => p.Status, "VISIBLE");
            if (!string.IsNullOrEmpty(userId)) filter &= f.Eq(p => p.UserId, userId);
            if (onlyReported) filter &= f.Gt(p => p.ReportCount, 0);

            var total = await _posts.CountDocumentsAsync(filter);
            var find = _posts.Find(filter);
            find = sort == "top"
                ? find.SortByDescending(p => p.LikeCount).ThenByDescending(p => p.CreatedAt)
                : find.SortByDescending(p => p.CreatedAt);
            var data = await find.Skip((page - 1) * pageSize).Limit(pageSize).ToListAsync();
            return new PaginationResponse<blog_post_model>
            {
                Data = data, Page = page, PageSize = pageSize,
                TotalCount = (int)total, TotalPages = (int)Math.Ceiling(total / (double)pageSize),
            };
        }

        public async Task<long> CountPostsSinceAsync(string userId, DateTime since) =>
            await _posts.CountDocumentsAsync(p => p.UserId == userId && p.CreatedAt >= since);

        public async Task DeletePostAsync(string id)
        {
            var post = await GetPostAsync(id);
            await _posts.DeleteOneAsync(MongoFilterHelpers.ById<blog_post_model>(id));
            await _comments.DeleteManyAsync(c => c.PostId == id);
            await _likes.DeleteManyAsync(l => l.PostId == id);
            if (post != null) await DeleteImagesAsync(post.ImageIds);
        }

        public async Task SetPostStatusAsync(string id, string status) =>
            await _posts.UpdateOneAsync(MongoFilterHelpers.ById<blog_post_model>(id), Builders<blog_post_model>.Update.Set(p => p.Status, status));

        public async Task<int> IncrementReportAsync(string id)
        {
            var u = Builders<blog_post_model>.Update.Inc(p => p.ReportCount, 1);
            var res = await _posts.FindOneAndUpdateAsync(MongoFilterHelpers.ById<blog_post_model>(id), u,
                new FindOneAndUpdateOptions<blog_post_model> { ReturnDocument = ReturnDocument.After });
            return res?.ReportCount ?? 0;
        }

        public async Task<string> SaveImageAsync(blog_image_model image) { await _images.InsertOneAsync(image); return image.Id; }

        public async Task<blog_image_model?> GetImageAsync(string id) =>
            await _images.Find(MongoFilterHelpers.ById<blog_image_model>(id)).FirstOrDefaultAsync();

        public async Task DeleteImagesAsync(IEnumerable<string> ids)
        {
            foreach (var id in ids) await _images.DeleteOneAsync(MongoFilterHelpers.ById<blog_image_model>(id));
        }

        public async Task<(bool Liked, int Count)> ToggleLikeAsync(string postId, string userId)
        {
            var existing = await _likes.Find(l => l.PostId == postId && l.UserId == userId).FirstOrDefaultAsync();
            bool liked;
            if (existing != null)
            {
                // Chỉ trừ khi thật sự xóa được 1 like, tránh trừ 2 lần nếu bấm trùng
                var del = await _likes.DeleteOneAsync(l => l.Id == existing.Id);
                if (del.DeletedCount > 0)
                    await _posts.UpdateOneAsync(MongoFilterHelpers.ById<blog_post_model>(postId), Builders<blog_post_model>.Update.Inc(p => p.LikeCount, -1));
                liked = false;
            }
            else
            {
                try
                {
                    await _likes.InsertOneAsync(new blog_like_model { PostId = postId, UserId = userId });
                    await _posts.UpdateOneAsync(MongoFilterHelpers.ById<blog_post_model>(postId), Builders<blog_post_model>.Update.Inc(p => p.LikeCount, 1));
                }
                catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey) { /* bấm đúp: đã like */ }
                liked = true;
            }
            var count = (int)await _likes.CountDocumentsAsync(l => l.PostId == postId);
            // Đồng bộ lại số đếm theo nguồn sự thật
            await _posts.UpdateOneAsync(MongoFilterHelpers.ById<blog_post_model>(postId), Builders<blog_post_model>.Update.Set(p => p.LikeCount, count));
            return (liked, count);
        }

        public async Task<HashSet<string>> GetLikedPostIdsAsync(string userId, IEnumerable<string> postIds)
        {
            var ids = postIds.ToList();
            if (ids.Count == 0) return new HashSet<string>();
            var liked = await _likes.Find(Builders<blog_like_model>.Filter.Eq(l => l.UserId, userId) & Builders<blog_like_model>.Filter.In(l => l.PostId, ids))
                .Project(l => l.PostId).ToListAsync();
            return liked.ToHashSet();
        }

        public async Task<List<blog_comment_model>> GetCommentsAsync(string postId, int limit) =>
            await _comments.Find(c => c.PostId == postId).SortBy(c => c.CreatedAt).Limit(limit).ToListAsync();

        public async Task<blog_comment_model?> GetCommentAsync(string id) =>
            await _comments.Find(MongoFilterHelpers.ById<blog_comment_model>(id)).FirstOrDefaultAsync();

        public async Task AddCommentAsync(blog_comment_model comment)
        {
            await _comments.InsertOneAsync(comment);
            await _posts.UpdateOneAsync(MongoFilterHelpers.ById<blog_post_model>(comment.PostId), Builders<blog_post_model>.Update.Inc(p => p.CommentCount, 1));
        }

        public async Task DeleteCommentAsync(blog_comment_model comment)
        {
            var del = await _comments.DeleteOneAsync(MongoFilterHelpers.ById<blog_comment_model>(comment.Id));
            if (del.DeletedCount > 0)
                await _posts.UpdateOneAsync(MongoFilterHelpers.ById<blog_post_model>(comment.PostId), Builders<blog_post_model>.Update.Inc(p => p.CommentCount, -1));
        }

        public async Task<List<(blog_post_model Post, int Likes)>> GetTopPostsSinceAsync(DateTime since, int limit)
        {
            var grouped = await _likes.Aggregate()
                .Match(l => l.CreatedAt >= since)
                .Group(l => l.PostId, g => new { PostId = g.Key, Likes = g.Count() })
                .SortByDescending(x => x.Likes)
                .Limit(limit * 3) // lấy dư vì có bài đã bị ẩn / xóa
                .ToListAsync();

            var result = new List<(blog_post_model, int)>();
            foreach (var g in grouped)
            {
                var post = await GetPostAsync(g.PostId);
                if (post is { Status: "VISIBLE" }) result.Add((post, g.Likes));
                if (result.Count >= limit) break;
            }
            return result;
        }
    }

    public class WishlistRepo : IWishlistRepo
    {
        private readonly IMongoCollection<wishlist_item_model> _col;
        public WishlistRepo(MongoContext c) { _col = c.Database.GetCollection<wishlist_item_model>("wishlists"); }

        public async Task<List<wishlist_item_model>> GetByUserAsync(string userId) =>
            await _col.Find(w => w.UserId == userId).SortByDescending(w => w.CreatedAt).ToListAsync();

        public async Task<bool> AddAsync(wishlist_item_model item)
        {
            try { await _col.InsertOneAsync(item); return true; }
            catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey) { return false; }
        }

        public async Task<bool> RemoveAsync(string userId, string productId) =>
            (await _col.DeleteOneAsync(w => w.UserId == userId && w.ProductId == productId)).DeletedCount > 0;

        public async Task<List<wishlist_item_model>> GetAllAsync() =>
            await _col.Find(FilterDefinition<wishlist_item_model>.Empty).ToListAsync();

        public async Task UpdateAlertStateAsync(string id, decimal priceAtAdd, bool lowStockAlerted) =>
            await _col.UpdateOneAsync(MongoFilterHelpers.ById<wishlist_item_model>(id),
                Builders<wishlist_item_model>.Update.Set(w => w.PriceAtAdd, priceAtAdd).Set(w => w.LowStockAlerted, lowStockAlerted));
    }

    public class LoyaltyRepo : ILoyaltyRepo
    {
        private readonly IMongoCollection<loyalty_account_model> _accounts;
        private readonly IMongoCollection<loyalty_txn_model> _txns;
        private readonly IMongoCollection<pet_birthday_log_model> _birthdays;

        public LoyaltyRepo(MongoContext c)
        {
            _accounts = c.Database.GetCollection<loyalty_account_model>("loyalty_accounts");
            _txns = c.Database.GetCollection<loyalty_txn_model>("loyalty_txns");
            _birthdays = c.Database.GetCollection<pet_birthday_log_model>("pet_birthday_logs");
        }

        public async Task<loyalty_account_model> GetAccountAsync(string userId) =>
            await _accounts.Find(a => a.UserId == userId).FirstOrDefaultAsync() ?? new loyalty_account_model { UserId = userId };

        public async Task<bool> ApplyAsync(string userId, int delta, string reason, string? refKey)
        {
            if (delta == 0) return false;

            // Trừ điểm: chỉ trừ khi đủ số dư (điều kiện nằm trong cùng lệnh update nên không bị đua)
            if (delta < 0)
            {
                var spend = await _accounts.UpdateOneAsync(
                    a => a.UserId == userId && a.Points >= -delta,
                    Builders<loyalty_account_model>.Update.Inc(a => a.Points, delta));
                if (spend.ModifiedCount == 0) return false;
            }

            // Ghi sổ trước (unique ref_key chặn cộng trùng), rồi mới đổi số dư
            try
            {
                await _txns.InsertOneAsync(new loyalty_txn_model { UserId = userId, Delta = delta, Reason = reason, RefKey = refKey });
            }
            catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
            {
                if (delta < 0) await _accounts.UpdateOneAsync(a => a.UserId == userId, Builders<loyalty_account_model>.Update.Inc(a => a.Points, -delta));
                return false;
            }

            if (delta > 0)
            {
                await _accounts.UpdateOneAsync(a => a.UserId == userId,
                    Builders<loyalty_account_model>.Update.Inc(a => a.Points, delta).Inc(a => a.LifetimePoints, delta),
                    new UpdateOptions { IsUpsert = true });
            }
            return true;
        }

        public async Task<List<loyalty_txn_model>> GetHistoryAsync(string userId, int limit) =>
            await _txns.Find(t => t.UserId == userId).SortByDescending(t => t.CreatedAt).Limit(limit).ToListAsync();

        public async Task<long> CountTodayAsync(string userId, string reasonPrefix, DateTime sinceUtc) =>
            await _txns.CountDocumentsAsync(t => t.UserId == userId && t.Delta > 0 && t.CreatedAt >= sinceUtc && t.Reason.StartsWith(reasonPrefix));

        public async Task<bool> TryMarkBirthdayAsync(string petId, int year)
        {
            try { await _birthdays.InsertOneAsync(new pet_birthday_log_model { PetId = petId, Year = year }); return true; }
            catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey) { return false; }
        }
    }

    /// <summary>Tạo index cho các collection mới (idempotent), gọi một lần lúc khởi động</summary>
    public static class EngagementIndexes
    {
        public static async Task EnsureAsync(MongoContext ctx)
        {
            var db = ctx.Database;
            await db.GetCollection<event_model>("events").Indexes.CreateManyAsync(new[]
            {
                new CreateIndexModel<event_model>(Builders<event_model>.IndexKeys.Descending(e => e.StartDate)),
            });
            await db.GetCollection<care_followup_model>("care_followups").Indexes.CreateManyAsync(new[]
            {
                new CreateIndexModel<care_followup_model>(Builders<care_followup_model>.IndexKeys.Ascending(x => x.DueDate)),
                new CreateIndexModel<care_followup_model>(Builders<care_followup_model>.IndexKeys.Ascending(x => x.CustomerId)),
                new CreateIndexModel<care_followup_model>(Builders<care_followup_model>.IndexKeys.Ascending(x => x.Status)),
            });
            await db.GetCollection<blog_post_model>("blog_posts").Indexes.CreateManyAsync(new[]
            {
                new CreateIndexModel<blog_post_model>(Builders<blog_post_model>.IndexKeys.Descending(p => p.CreatedAt)),
                new CreateIndexModel<blog_post_model>(Builders<blog_post_model>.IndexKeys.Descending(p => p.LikeCount)),
                new CreateIndexModel<blog_post_model>(Builders<blog_post_model>.IndexKeys.Ascending(p => p.UserId)),
            });
            await db.GetCollection<blog_comment_model>("blog_comments").Indexes.CreateOneAsync(
                new CreateIndexModel<blog_comment_model>(Builders<blog_comment_model>.IndexKeys.Ascending(c => c.PostId)));
            await db.GetCollection<blog_like_model>("blog_likes").Indexes.CreateManyAsync(new[]
            {
                new CreateIndexModel<blog_like_model>(Builders<blog_like_model>.IndexKeys.Ascending(l => l.PostId).Ascending(l => l.UserId), new CreateIndexOptions { Unique = true }),
                new CreateIndexModel<blog_like_model>(Builders<blog_like_model>.IndexKeys.Ascending(l => l.CreatedAt)),
            });
            await db.GetCollection<wishlist_item_model>("wishlists").Indexes.CreateOneAsync(
                new CreateIndexModel<wishlist_item_model>(Builders<wishlist_item_model>.IndexKeys.Ascending(w => w.UserId).Ascending(w => w.ProductId), new CreateIndexOptions { Unique = true }));
            await db.GetCollection<loyalty_account_model>("loyalty_accounts").Indexes.CreateOneAsync(
                new CreateIndexModel<loyalty_account_model>(Builders<loyalty_account_model>.IndexKeys.Ascending(a => a.UserId), new CreateIndexOptions { Unique = true }));
            // Chỉ ép unique khi ref_key có giá trị (giao dịch không cần chống trùng thì để trống)
            await db.GetCollection<loyalty_txn_model>("loyalty_txns").Indexes.CreateManyAsync(new[]
            {
                new CreateIndexModel<loyalty_txn_model>(Builders<loyalty_txn_model>.IndexKeys.Ascending(t => t.RefKey),
                    new CreateIndexOptions<loyalty_txn_model> { Unique = true, PartialFilterExpression = Builders<loyalty_txn_model>.Filter.Type(t => t.RefKey, MongoDB.Bson.BsonType.String) }),
                new CreateIndexModel<loyalty_txn_model>(Builders<loyalty_txn_model>.IndexKeys.Ascending(t => t.UserId).Descending(t => t.CreatedAt)),
            });
            await db.GetCollection<pet_birthday_log_model>("pet_birthday_logs").Indexes.CreateOneAsync(
                new CreateIndexModel<pet_birthday_log_model>(Builders<pet_birthday_log_model>.IndexKeys.Ascending(b => b.PetId).Ascending(b => b.Year), new CreateIndexOptions { Unique = true }));
            await db.GetCollection<ECommerceAI.Models.Coupon.coupon_model>("coupons").Indexes.CreateOneAsync(
                new CreateIndexModel<ECommerceAI.Models.Coupon.coupon_model>(Builders<ECommerceAI.Models.Coupon.coupon_model>.IndexKeys.Ascending(c => c.Code)));
        }
    }
}
