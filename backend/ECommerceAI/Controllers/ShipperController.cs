using Microsoft.AspNetCore.Mvc;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Models.Order;
using ECommerceAI.Models.User;
using Microsoft.AspNetCore.Authorization;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Controllers
{
    [ApiController]
    [Route("api/shipper")]
    public class ShipperController : ControllerBase
    {
        private readonly IOrderRepo _orderRepo;
        private readonly INotificationService _notificationService;
        private readonly IOrderWorkflowService _workflow;
        private readonly ILogger<ShipperController> _logger;

        public ShipperController(IOrderRepo orderRepo, INotificationService notificationService, IOrderWorkflowService workflow, ILogger<ShipperController> logger)
        {
            _orderRepo = orderRepo;
            _notificationService = notificationService;
            _workflow = workflow;
            _logger = logger;
        }

        /// <summary>
        /// GET /api/shipper/orders/available - Lấy danh sách đơn hàng chờ giao (Status = PROCESSING hoặc PAID)
        /// </summary>
        [HttpGet("orders/available")]
        public async Task<IActionResult> GetAvailableOrders([FromQuery] int page = 1, [FromQuery] int pageSize = 10)
        {
            try
            {
                var result = await _orderRepo.GetAvailableForShipperAsync(page, pageSize);
                _logger.LogInformation($"Found {result.TotalCount} available orders for shipper (page {page}, pageSize {pageSize})");
                return Ok(new { status = 200, message = "Success", data = result });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting available orders");
                return StatusCode(500, new { status = 500, message = "Internal Server Error" });
            }
        }

        /// <summary>
        /// POST /api/shipper/orders/{id}/accept - Shipper nhận đơn
        /// </summary>
        [HttpPost("orders/{id}/accept")]
        public async Task<IActionResult> AcceptOrder(string id, [FromQuery] string shipperId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(shipperId))
                {
                    return BadRequest(new { status = 400, message = "shipperId là bắt buộc" });
                }

                var order = await _orderRepo.GetByIdAsync(id);
                if (order == null)
                {
                    return NotFound(new { status = 404, message = "Order not found" });
                }

                // Đơn PAID chưa từng qua bước xác nhận nên trừ kho tại đây (idempotent, đơn đã trừ thì bỏ qua)
                if (order.Status == OrderStatus.PAID)
                {
                    var stockError = await _workflow.DeductStockAsync(order);
                    if (stockError != null)
                    {
                        return BadRequest(new { status = 400, message = stockError });
                    }
                }

                // Gán shipper atomic: nếu 2 shipper cùng nhận thì chỉ người đầu tiên thành công
                var before = await _orderRepo.TryAssignShipperAsync(id, shipperId);
                if (before == null)
                {
                    var latest = await _orderRepo.GetByIdAsync(id);
                    var msg = latest != null && !string.IsNullOrEmpty(latest.ShipperId)
                        ? "Order already assigned to another shipper"
                        : $"Order is not available for shipping. Current status: {latest?.Status}";
                    return BadRequest(new { status = 400, message = msg });
                }

                order = before;
                order.ShipperId = shipperId;
                order.Status = OrderStatus.SHIPPING;

                // Log status (dùng trạng thái thật trước khi nhận, không mặc định PROCESSING)
                await _orderRepo.AddStatusLogAsync(new order_status_log_model
                {
                    OrderId = id,
                    OldStatus = before.Status,
                    NewStatus = OrderStatus.SHIPPING,
                    ChangedByUserId = shipperId,
                    Note = "Shipper accepted order"
                });

                if (!string.IsNullOrEmpty(order.CustomerId))
                {
                    await _notificationService.CreateNotificationAsync(
                        order.CustomerId,
                        "Đơn hàng đang được giao",
                        $"Đơn hàng #{order.OrderCode} đã được shipper tiếp nhận và đang trên đường giao đến bạn.",
                        "ORDER_STATUS",
                        $"/orders/{id}"
                    );
                }

                return Ok(new { status = 200, message = "Order accepted successfully", data = order });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error accepting order");
                return StatusCode(500, new { status = 500, message = "Internal Server Error" });
            }
        }

        /// <summary>
        /// GET /api/shipper/orders/my-orders - Lấy danh sách đơn đang giao của shipper
        /// </summary>
        [HttpGet("orders/my-orders")]
        public async Task<IActionResult> GetMyOrders([FromQuery] string shipperId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
        {
            try
            {
                var result = await _orderRepo.GetByShipperIdAsync(shipperId, page, pageSize, OrderStatus.SHIPPING);
                return Ok(new { status = 200, message = "Success", data = result });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting my orders");
                return StatusCode(500, new { status = 500, message = "Internal Server Error" });
            }
        }

        /// <summary>
        /// POST /api/shipper/orders/{id}/complete - Hoàn thành đơn hàng (Giao thành công)
        /// </summary>
        [HttpPost("orders/{id}/complete")]
        public async Task<IActionResult> CompleteOrder(string id, [FromQuery] string shipperId)
        {
            try
            {
                var order = await _orderRepo.GetByIdAsync(id);
                if (order == null)
                {
                    return NotFound(new { status = 404, message = "Order not found" });
                }

                if (order.ShipperId != shipperId)
                {
                    // Forbid() cần authentication scheme (dự án chưa cấu hình) nên sẽ ném lỗi 500, trả 403 trực tiếp
                    return StatusCode(403, new { status = 403, message = "You can only complete your own orders" });
                }

                // Hoàn tất qua workflow để cập nhật cả payment record (COD: thu tiền khi giao)
                var result = await _workflow.CompleteAsync(order, shipperId, "Order delivered successfully");
                if (!result.Success)
                {
                    return StatusCode(result.StatusCode, new { status = result.StatusCode, message = result.Message });
                }
                order = result.Order!;

                return Ok(new { status = 200, message = "Order completed successfully", data = order });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error completing order");
                return StatusCode(500, new { status = 500, message = "Internal Server Error" });
            }
        }

        /// <summary>
        /// POST /api/shipper/orders/{id}/cancel - Shipper hủy đơn đã nhận (chưa giao)
        /// </summary>
        [HttpPost("orders/{id}/cancel")]
        public async Task<IActionResult> CancelOrder(string id, [FromQuery] string shipperId, [FromBody] string? reason = null)
        {
            try
            {
                var order = await _orderRepo.GetByIdAsync(id);
                if (order == null)
                {
                    return NotFound(new { status = 404, message = "Order not found" });
                }

                if (order.ShipperId != shipperId)
                {
                    return StatusCode(403, new { status = 403, message = "You can only cancel your own orders" });
                }

                if (order.Status != OrderStatus.SHIPPING)
                {
                    return BadRequest(new { status = 400, message = "Only orders in SHIPPING status can be cancelled" });
                }

                var oldStatus = order.Status;
                // Chuyển về PROCESSING và xóa ShipperId để đơn hàng hiển thị lại cho shipper khác
                order.Status = OrderStatus.PROCESSING;
                order.ShipperId = null;
                if (!string.IsNullOrEmpty(reason))
                {
                    order.Note = string.IsNullOrEmpty(order.Note) 
                        ? $"[Shipper Cancelled]: {reason}" 
                        : $"{order.Note}\n[Shipper Cancelled]: {reason}";
                }
                order.UpdatedAt = DateTime.UtcNow;

                await _orderRepo.UpdateAsync(id, order);

                // Log status
                await _orderRepo.AddStatusLogAsync(new order_status_log_model
                {
                    OrderId = id,
                    OldStatus = oldStatus,
                    NewStatus = OrderStatus.PROCESSING,
                    ChangedByUserId = shipperId,
                    Note = $"Shipper cancelled order: {reason ?? "No reason provided"}"
                });

                return Ok(new { status = 200, message = "Order cancelled successfully. Order is now available for other shippers.", data = order });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error cancelling order");
                return StatusCode(500, new { status = 500, message = "Internal Server Error" });
            }
        }

        /// <summary>
        /// POST /api/shipper/orders/{id}/fail - Giao hàng thất bại
        /// </summary>
        [HttpPost("orders/{id}/fail")]
        public async Task<IActionResult> FailOrder(string id, [FromQuery] string shipperId, [FromBody] string reason)
        {
            try
            {
                var order = await _orderRepo.GetByIdAsync(id);
                if (order == null)
                {
                    return NotFound(new { status = 404, message = "Order not found" });
                }

                if (order.ShipperId != shipperId)
                {
                    return StatusCode(403, new { status = 403, message = "You can only update your own orders" });
                }

                if (order.Status != OrderStatus.SHIPPING)
                {
                    return BadRequest(new { status = 400, message = "Order is not in shipping status" });
                }

                var oldStatus = order.Status;
                // Chuyển về PENDING_CONFIRM để Admin gọi lại khách rồi xác nhận lại hoặc hủy.
                // Kho đã trừ vẫn giữ nguyên: xác nhận lại sẽ không trừ lần 2, hủy sẽ hoàn kho (xem OrderWorkflowService).
                order.Status = OrderStatus.PENDING_CONFIRM; 
                order.ShipperId = null; // Bỏ shipper để người khác có thể nhận hoặc admin xử lý
                order.Note = string.IsNullOrEmpty(order.Note)
                    ? $"[Shipper Failed]: {reason}"
                    : $"{order.Note}\n[Shipper Failed]: {reason}";
                order.UpdatedAt = DateTime.UtcNow;

                await _orderRepo.UpdateAsync(id, order);

                // Log status
                await _orderRepo.AddStatusLogAsync(new order_status_log_model
                {
                    OrderId = id,
                    OldStatus = oldStatus,
                    NewStatus = OrderStatus.PENDING_CONFIRM,
                    ChangedByUserId = shipperId,
                    Note = $"Delivery failed: {reason}"
                });

                // Create Notification
                await _notificationService.CreateNotificationAsync(
                    order.CustomerId,
                    "Giao hàng thất bại",
                    $"Đơn hàng #{order.OrderCode} giao không thành công. Lý do: {reason}. Vui lòng liên hệ CSKH.",
                    "ORDER_STATUS",
                    $"/orders/{id}"
                );

                return Ok(new { status = 200, message = "Order marked as failed", data = order });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error failing order");
                return StatusCode(500, new { status = 500, message = "Internal Server Error" });
            }
        }

        /// <summary>
        /// GET /api/shipper/history - Lịch sử giao hàng
        /// </summary>
        [HttpGet("history")]
        public async Task<IActionResult> GetHistory([FromQuery] string shipperId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
        {
            try
            {
                // Lấy các đơn đã hoàn thành bởi shipper này
                var result = await _orderRepo.GetByShipperIdAsync(shipperId, page, pageSize, OrderStatus.COMPLETED);
                return Ok(new { status = 200, message = "Success", data = result });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting history");
                return StatusCode(500, new { status = 500, message = "Internal Server Error" });
            }
        }
    }
}
