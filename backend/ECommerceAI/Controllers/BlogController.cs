using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ECommerceAI.DTOs.Engagement;
using ECommerceAI.Models.Engagement;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Implementations;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Controllers
{
    /// <summary>Blog: khách đăng ảnh thú cưng, mọi người cùng xem, thích và bình luận</summary>
    [ApiController]
    [Route("api/blog")]
    public class BlogController : ControllerBase
    {
        private const int MaxImagesPerPost = 4;
        private const long MaxImageBytes = 10 * 1024 * 1024;
        private const int MaxPostsPerDay = 10;
        private const int MaxCaptionLength = 1000;
        private const int MaxCommentLength = 500;
        private static readonly int[] LikeMilestones = { 1, 5, 10, 25, 50, 100 };

        private readonly IBlogRepo _blog;
        private readonly IUserRepo _users;
        private readonly INotificationService _notifications;
        private readonly ILoyaltyService _loyalty;
        private readonly ILogger<BlogController> _logger;

        public BlogController(IBlogRepo blog, IUserRepo users, INotificationService notifications, ILoyaltyService loyalty, ILogger<BlogController> logger)
        { _blog = blog; _users = users; _notifications = notifications; _loyalty = loyalty; _logger = logger; }

        private IActionResult Bad(string message) => BadRequest(new { status = 400, message, data = (object?)null });
        private IActionResult NotFoundMsg(string message = "Không tìm thấy bài viết") => NotFound(new { status = 404, message, data = (object?)null });

        private object PostView(blog_post_model p, HashSet<string> liked) => new
        {
            id = p.Id,
            userId = p.UserId,
            userName = p.UserName,
            caption = p.Caption,
            petName = p.PetName,
            images = p.ImageIds.Select(id => $"/api/blog/images/{id}"),
            likeCount = p.LikeCount,
            commentCount = p.CommentCount,
            likedByMe = liked.Contains(p.Id),
            canDelete = User.UserId() == p.UserId || User.IsAdmin(),
            status = p.Status,
            reportCount = User.IsAdmin() ? p.ReportCount : 0,
            createdAt = p.CreatedAt,
        };

        private async Task<IEnumerable<object>> ViewsAsync(IEnumerable<blog_post_model> posts)
        {
            var list = posts.ToList();
            var userId = User.UserId();
            var liked = userId == null ? new HashSet<string>() : await _blog.GetLikedPostIdsAsync(userId, list.Select(p => p.Id));
            return list.Select(p => PostView(p, liked)).ToList();
        }

        [HttpGet("posts")]
        public async Task<IActionResult> Posts([FromQuery] string sort = "new", [FromQuery] string? userId = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
        {
            page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 30);
            // Chỉ admin mới thấy bài đã bị ẩn; chủ bài xem bài của mình qua userId vẫn không thấy bài bị ẩn
            var result = await _blog.QueryPostsAsync(sort, userId, includeHidden: false, onlyReported: false, page, pageSize);
            return Ok(new { status = 200, message = "Success", data = new { items = await ViewsAsync(result.Data), page, totalPages = result.TotalPages, totalCount = result.TotalCount } });
        }

        [Authorize]
        [HttpPost("posts")]
        [RequestSizeLimit(60_000_000)]
        public async Task<IActionResult> CreatePost([FromForm] string? caption, [FromForm] string? petName, [FromForm] List<IFormFile> images)
        {
            caption = caption?.Trim() ?? string.Empty;
            if (images.Count == 0) return Bad("Vui lòng chọn ít nhất 1 ảnh");
            if (images.Count > MaxImagesPerPost) return Bad($"Mỗi bài tối đa {MaxImagesPerPost} ảnh");
            if (caption.Length > MaxCaptionLength) return Bad($"Nội dung tối đa {MaxCaptionLength} ký tự");

            var userId = User.UserId()!;
            if (await _blog.CountPostsSinceAsync(userId, DateTime.UtcNow.AddDays(-1)) >= MaxPostsPerDay)
                return StatusCode(429, new { status = 429, message = "Bạn đăng quá nhiều bài trong 24 giờ, vui lòng thử lại sau", data = (object?)null });

            var user = await _users.GetByIdAsync(userId);
            var imageIds = new List<string>();
            try
            {
                foreach (var file in images)
                {
                    if (file.Length == 0 || file.Length > MaxImageBytes) throw new InvalidOperationException("Mỗi ảnh tối đa 10MB");
                    await using var stream = file.OpenReadStream();
                    var bytes = BlogImageProcessor.Process(stream);
                    if (bytes == null) throw new InvalidOperationException($"Tệp \"{file.FileName}\" không phải ảnh hợp lệ");
                    imageIds.Add(await _blog.SaveImageAsync(new blog_image_model { Data = bytes, UserId = userId }));
                }
            }
            catch (InvalidOperationException ex)
            {
                await _blog.DeleteImagesAsync(imageIds); // không để lại ảnh mồ côi
                return Bad(ex.Message);
            }

            var post = new blog_post_model
            {
                UserId = userId,
                UserName = string.IsNullOrWhiteSpace(user?.Name) ? (user?.Username ?? "Người dùng") : user!.Name,
                Caption = caption,
                PetName = string.IsNullOrWhiteSpace(petName) ? null : petName.Trim(),
                ImageIds = imageIds,
            };
            await _blog.CreatePostAsync(post);
            await _loyalty.AwardPostAsync(userId);
            return Ok(new { status = 200, message = "Đã đăng bài", data = PostView(post, new HashSet<string>()) });
        }

        [Authorize]
        [HttpDelete("posts/{id}")]
        public async Task<IActionResult> DeletePost(string id)
        {
            var post = await _blog.GetPostAsync(id);
            if (post == null) return NotFoundMsg();
            if (post.UserId != User.UserId() && !User.IsAdmin()) return StatusCode(403, new { status = 403, message = "Bạn không có quyền xóa bài này", data = (object?)null });
            await _blog.DeletePostAsync(id);
            return Ok(new { status = 200, message = "Đã xóa bài viết", data = (object?)null });
        }

        [Authorize]
        [HttpPost("posts/{id}/like")]
        public async Task<IActionResult> Like(string id)
        {
            var post = await _blog.GetPostAsync(id);
            if (post == null || post.Status != "VISIBLE") return NotFoundMsg();
            var userId = User.UserId()!;
            var (liked, count) = await _blog.ToggleLikeAsync(id, userId);

            if (liked && post.UserId != userId)
            {
                await _loyalty.AwardLikeReceivedAsync(post.UserId, id, userId);
                // Chỉ báo ở các mốc để chủ bài không bị ngập thông báo
                if (LikeMilestones.Contains(count))
                    await _notifications.CreateNotificationAsync(post.UserId, "❤️ Ảnh của bạn được yêu thích",
                        count == 1 ? "Có người vừa thích ảnh của bạn." : $"Ảnh của bạn đã nhận {count} lượt thích.", "BLOG", "/blog");
            }
            return Ok(new { status = 200, message = "Success", data = new { liked, likeCount = count } });
        }

        [Authorize]
        [HttpPost("posts/{id}/report")]
        public async Task<IActionResult> Report(string id)
        {
            var post = await _blog.GetPostAsync(id);
            if (post == null) return NotFoundMsg();
            await _blog.IncrementReportAsync(id);
            return Ok(new { status = 200, message = "Cảm ơn bạn, chúng tôi sẽ xem xét bài viết này", data = (object?)null });
        }

        [HttpGet("posts/{id}/comments")]
        public async Task<IActionResult> Comments(string id)
        {
            var comments = await _blog.GetCommentsAsync(id, 200);
            var me = User.UserId();
            return Ok(new
            {
                status = 200, message = "Success",
                data = comments.Select(c => new { id = c.Id, userId = c.UserId, userName = c.UserName, text = c.Text, createdAt = c.CreatedAt, canDelete = me == c.UserId || User.IsAdmin() }),
            });
        }

        [Authorize]
        [HttpPost("posts/{id}/comments")]
        public async Task<IActionResult> AddComment(string id, [FromBody] CommentRequest r)
        {
            var text = r.Text?.Trim() ?? string.Empty;
            if (text.Length == 0) return Bad("Vui lòng nhập bình luận");
            if (text.Length > MaxCommentLength) return Bad($"Bình luận tối đa {MaxCommentLength} ký tự");

            var post = await _blog.GetPostAsync(id);
            if (post == null || post.Status != "VISIBLE") return NotFoundMsg();

            var userId = User.UserId()!;
            var user = await _users.GetByIdAsync(userId);
            var name = string.IsNullOrWhiteSpace(user?.Name) ? (user?.Username ?? "Người dùng") : user!.Name;
            var comment = new blog_comment_model { PostId = id, UserId = userId, UserName = name, Text = text };
            await _blog.AddCommentAsync(comment);

            if (post.UserId != userId)
                await _notifications.CreateNotificationAsync(post.UserId, "💬 Bình luận mới",
                    $"{name}: {(text.Length > 60 ? text[..60] + "…" : text)}", "BLOG", "/blog");

            return Ok(new { status = 200, message = "Đã bình luận", data = new { id = comment.Id, userId, userName = name, text, createdAt = comment.CreatedAt, canDelete = true } });
        }

        [Authorize]
        [HttpDelete("comments/{id}")]
        public async Task<IActionResult> DeleteComment(string id)
        {
            var comment = await _blog.GetCommentAsync(id);
            if (comment == null) return NotFoundMsg("Không tìm thấy bình luận");
            if (comment.UserId != User.UserId() && !User.IsAdmin()) return StatusCode(403, new { status = 403, message = "Bạn không có quyền xóa bình luận này", data = (object?)null });
            await _blog.DeleteCommentAsync(comment);
            return Ok(new { status = 200, message = "Đã xóa bình luận", data = (object?)null });
        }

        /// <summary>Bài được thích nhiều nhất 7 ngày qua</summary>
        [HttpGet("pet-of-week")]
        public async Task<IActionResult> PetOfWeek([FromQuery] int limit = 3)
        {
            var top = await _blog.GetTopPostsSinceAsync(DateTime.UtcNow.AddDays(-7), Math.Clamp(limit, 1, 10));
            var liked = User.UserId() == null ? new HashSet<string>() : await _blog.GetLikedPostIdsAsync(User.UserId()!, top.Select(t => t.Post.Id));
            return Ok(new { status = 200, message = "Success", data = top.Select(t => new { weeklyLikes = t.Likes, post = PostView(t.Post, liked) }) });
        }

        /// <summary>Ảnh blog. Ảnh không đổi nên cho trình duyệt nhớ lâu</summary>
        [HttpGet("images/{id}")]
        public async Task<IActionResult> Image(string id)
        {
            var image = await _blog.GetImageAsync(id);
            if (image == null) return NotFound();
            Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return File(image.Data, image.ContentType);
        }

        // ===== Admin: kiểm duyệt =====

        [Authorize(Roles = Roles.Admin)]
        [HttpGet("admin/posts")]
        public async Task<IActionResult> AdminPosts([FromQuery] bool reported = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            var result = await _blog.QueryPostsAsync("new", null, includeHidden: true, onlyReported: reported, Math.Max(1, page), Math.Clamp(pageSize, 1, 50));
            return Ok(new { status = 200, message = "Success", data = new { items = await ViewsAsync(result.Data), page, totalPages = result.TotalPages, totalCount = result.TotalCount } });
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpPost("admin/posts/{id}/visibility")]
        public async Task<IActionResult> SetVisibility(string id, [FromQuery] bool visible)
        {
            var post = await _blog.GetPostAsync(id);
            if (post == null) return NotFoundMsg();
            await _blog.SetPostStatusAsync(id, visible ? "VISIBLE" : "HIDDEN");
            return Ok(new { status = 200, message = visible ? "Đã hiện bài viết" : "Đã ẩn bài viết", data = (object?)null });
        }
    }
}
