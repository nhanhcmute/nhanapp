using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ECommerceAI.Services.Interfaces;
using ECommerceAI.Repositories.Interfaces;

namespace ECommerceAI.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/notifications")]
    public class NotificationController : ControllerBase
    {
        private readonly INotificationService _notificationService;
        private readonly ILogger<NotificationController> _logger;

        private readonly INotificationRepo _notificationRepo;

        public NotificationController(INotificationService notificationService, INotificationRepo notificationRepo, ILogger<NotificationController> logger)
        {
            _notificationRepo = notificationRepo;
            _notificationService = notificationService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> GetNotifications([FromQuery] int page = 1, [FromQuery] int pageSize = 10)
        {
            try
            {
                var notifications = await _notificationService.GetUserNotificationsAsync(User.UserId()!, page, pageSize);
                return Ok(new { status = 200, message = "Success", data = notifications });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting notifications");
                return StatusCode(500, new { status = 500, message = "Internal Server Error" });
            }
        }

        [HttpGet("unread-count")]
        public async Task<IActionResult> GetUnreadCount()
        {
            try
            {
                var count = await _notificationService.GetUnreadCountAsync(User.UserId()!);
                return Ok(new { status = 200, message = "Success", data = new { count } });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting unread count");
                return StatusCode(500, new { status = 500, message = "Internal Server Error" });
            }
        }

        [HttpPost("{id}/mark-read")]
        public async Task<IActionResult> MarkAsRead(string id)
        {
            try
            {
                var notification = await _notificationRepo.GetByIdAsync(id);
                if (notification == null || notification.UserId != User.UserId())
                {
                    return NotFound(new { status = 404, message = "Notification not found" });
                }

                await _notificationService.MarkAsReadAsync(id);
                return Ok(new { status = 200, message = "Marked as read" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marking as read");
                return StatusCode(500, new { status = 500, message = "Internal Server Error" });
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            try
            {
                // Chỉ được xóa thông báo của chính mình
                var notification = await _notificationRepo.GetByIdAsync(id);
                if (notification == null || notification.UserId != User.UserId())
                {
                    return NotFound(new { status = 404, message = "Notification not found" });
                }

                await _notificationService.DeleteAsync(id);
                return Ok(new { status = 200, message = "Deleted" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting notification");
                return StatusCode(500, new { status = 500, message = "Internal Server Error" });
            }
        }

        [HttpDelete("read")]
        public async Task<IActionResult> DeleteRead()
        {
            try
            {
                await _notificationService.DeleteReadAsync(User.UserId()!);
                return Ok(new { status = 200, message = "Read notifications deleted" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting read notifications");
                return StatusCode(500, new { status = 500, message = "Internal Server Error" });
            }
        }

        [HttpPost("mark-all-read")]
        public async Task<IActionResult> MarkAllAsRead()
        {
            try
            {
                await _notificationService.MarkAllAsReadAsync(User.UserId()!);
                return Ok(new { status = 200, message = "All marked as read" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marking all as read");
                return StatusCode(500, new { status = 500, message = "Internal Server Error" });
            }
        }
    }
}
