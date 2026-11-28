using Microsoft.AspNetCore.Mvc;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.DTOs.Admin;
using ECommerceAI.Models.Order;
using ECommerceAI.Models.Payment;
using ECommerceAI.Models.Product;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Controllers
{
    [ApiController]
    [Route("api/admin/orders")]
    public class AdminOrderController : ControllerBase
    {
        private readonly IOrderRepo _orderRepo;
        private readonly IPaymentRepo _paymentRepo;
        private readonly IInventoryRepo _inventoryRepo;
        private readonly IProductRepo _productRepo;
        private readonly INotificationService _notificationService;
        private readonly IOrderWorkflowService _workflow;
        private readonly ILogger<AdminOrderController> _logger;

        public AdminOrderController(
            IOrderRepo orderRepo,
            IPaymentRepo paymentRepo,
            IInventoryRepo inventoryRepo,
            IProductRepo productRepo,
            INotificationService notificationService,
            IOrderWorkflowService workflow,
            ILogger<AdminOrderController> logger)
        {
            _orderRepo = orderRepo;
            _paymentRepo = paymentRepo;
            _inventoryRepo = inventoryRepo;
            _productRepo = productRepo;
            _notificationService = notificationService;
            _workflow = workflow;
            _logger = logger;
        }

        /// <summary>
        /// GET /api/admin/orders - Lấy danh sách đơn hàng với filter
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetOrders([FromQuery] OrderQueryRequest request)
        {
            try
            {
                OrderStatus? status = null;
                if (!string.IsNullOrEmpty(request.Status) && Enum.TryParse<OrderStatus>(request.Status, out var parsedStatus))
                {
                    status = parsedStatus;
                }

                PaymentStatus? paymentStatus = null;
                if (!string.IsNullOrEmpty(request.PaymentStatus) && Enum.TryParse<PaymentStatus>(request.PaymentStatus, out var parsedPaymentStatus))
                {
                    paymentStatus = parsedPaymentStatus;
                }

                var result = await _orderRepo.GetOrdersAsync(
                    request.Page,
                    request.PageSize,
                    status,
                    paymentStatus,
                    request.DateFrom,
                    request.DateTo,
                    request.Keyword
                );

                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = result
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting orders");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi lấy danh sách đơn hàng",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// GET /api/admin/orders/{orderId} - Lấy chi tiết đơn hàng + log trạng thái
        /// </summary>
        [HttpGet("{orderId}")]
        public async Task<IActionResult> GetOrderDetail(string orderId)
        {
            try
            {
                var order = await _orderRepo.GetByIdAsync(orderId);
                if (order == null)
                {
                    return NotFound(new
                    {
                        status = 404,
                        message = "Không tìm thấy đơn hàng",
                        data = (object?)null
                    });
                }

                var items = await _orderRepo.GetOrderItemsAsync(orderId);
                var statusLogs = await _orderRepo.GetStatusLogsAsync(orderId);
                var payment = await _paymentRepo.GetByOrderIdAsync(orderId);

                // Batch load products để lấy image và description
                var productIds = items.Select(i => i.ProductId).Distinct().ToList();
                var productsDict = await _productRepo.GetByIdsAsync(productIds);

                // Tạo response items với image và description
                var itemsWithDetails = items.Select(item =>
                {
                    // Thử tìm product bằng ProductId trực tiếp
                    productsDict.TryGetValue(item.ProductId, out var product);
                    
                    // Nếu không tìm thấy, thử tìm bằng cách so sánh Id
                    if (product == null)
                    {
                        product = productsDict.Values.FirstOrDefault(p => p.Id == item.ProductId);
                    }
                    
                    return new
                    {
                        item.Id,
                        item.OrderId,
                        item.ProductId,
                        item.ProductVariantId,
                        item.ProductName,
                        item.Sku,
                        item.Quantity,
                        item.UnitPrice,
                        item.TotalPrice,
                        Image = product?.Image,
                        Description = product?.Description
                    };
                }).ToList();

                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = new
                    {
                        Order = order,
                        Items = itemsWithDetails,
                        StatusLogs = statusLogs,
                        Payment = payment
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting order detail");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi lấy chi tiết đơn hàng",
                    data = (object?)null
                });
            }
        }

        // Chuyển kết quả của workflow sang response chuẩn { status, message, data }
        private IActionResult ToResponse(OrderActionResult result)
        {
            return StatusCode(result.StatusCode, new
            {
                status = result.StatusCode,
                message = result.Message,
                data = (object?)result.Order
            });
        }

        private IActionResult OrderNotFound() => NotFound(new
        {
            status = 404,
            message = "Không tìm thấy đơn hàng",
            data = (object?)null
        });

        private IActionResult ServerError(Exception ex, string logMessage, string message)
        {
            _logger.LogError(ex, logMessage);
            return StatusCode(500, new { status = 500, message, data = (object?)null });
        }

        /// <summary>
        /// PATCH /api/admin/orders/{orderId} - Admin cập nhật trạng thái / ghi chú đơn hàng.
        /// Đổi trạng thái sẽ đi qua đúng nghiệp vụ (xác nhận, giao, hoàn tất, hủy, hoàn trả)
        /// để không bỏ sót trừ/hoàn kho và cập nhật thanh toán.
        /// </summary>
        [HttpPatch("{orderId}")]
        public async Task<IActionResult> UpdateOrder(string orderId, [FromBody] UpdateOrderRequest request, [FromQuery] string? adminUserId)
        {
            try
            {
                var order = await _orderRepo.GetByIdAsync(orderId);
                if (order == null) return OrderNotFound();

                if (!string.IsNullOrEmpty(request.Status))
                {
                    if (!Enum.TryParse<OrderStatus>(request.Status, true, out var newStatus) || !Enum.IsDefined(newStatus))
                    {
                        return BadRequest(new
                        {
                            status = 400,
                            message = $"Trạng thái không hợp lệ: {request.Status}",
                            data = (object?)null
                        });
                    }

                    if (newStatus != order.Status)
                    {
                        return ToResponse(await _workflow.ChangeStatusAsync(order, newStatus, adminUserId, request.AdminNote));
                    }
                }

                // Chỉ cập nhật ghi chú
                if (!string.IsNullOrEmpty(request.AdminNote))
                {
                    order.AdminNote = request.AdminNote;
                    await _orderRepo.UpdateAsync(orderId, order);
                }

                return Ok(new
                {
                    status = 200,
                    message = "Cập nhật đơn hàng thành công",
                    data = order
                });
            }
            catch (Exception ex)
            {
                return ServerError(ex, "Error updating order", "Đã xảy ra lỗi khi cập nhật đơn hàng");
            }
        }

        /// <summary>
        /// POST /api/admin/orders/{orderId}/confirm - Admin xác nhận đơn (trừ kho)
        /// </summary>
        [HttpPost("{orderId}/confirm")]
        public async Task<IActionResult> ConfirmOrder(string orderId, [FromQuery] string? adminUserId)
        {
            try
            {
                var order = await _orderRepo.GetByIdAsync(orderId);
                if (order == null) return OrderNotFound();
                return ToResponse(await _workflow.ConfirmAsync(order, adminUserId));
            }
            catch (Exception ex)
            {
                return ServerError(ex, "Error confirming order", "Đã xảy ra lỗi khi xác nhận đơn hàng");
            }
        }

        /// <summary>
        /// POST /api/admin/orders/{orderId}/ship - Admin bàn giao đơn cho vận chuyển
        /// </summary>
        [HttpPost("{orderId}/ship")]
        public async Task<IActionResult> ShipOrder(string orderId, [FromQuery] string? adminUserId)
        {
            try
            {
                var order = await _orderRepo.GetByIdAsync(orderId);
                if (order == null) return OrderNotFound();
                return ToResponse(await _workflow.ShipAsync(order, adminUserId));
            }
            catch (Exception ex)
            {
                return ServerError(ex, "Error shipping order", "Đã xảy ra lỗi khi cập nhật trạng thái giao hàng");
            }
        }

        /// <summary>
        /// POST /api/admin/orders/{orderId}/complete - Admin hoàn tất đơn
        /// </summary>
        [HttpPost("{orderId}/complete")]
        public async Task<IActionResult> CompleteOrder(string orderId, [FromQuery] string? adminUserId)
        {
            try
            {
                var order = await _orderRepo.GetByIdAsync(orderId);
                if (order == null) return OrderNotFound();
                return ToResponse(await _workflow.CompleteAsync(order, adminUserId));
            }
            catch (Exception ex)
            {
                return ServerError(ex, "Error completing order", "Đã xảy ra lỗi khi hoàn tất đơn hàng");
            }
        }

        /// <summary>
        /// POST /api/admin/orders/{orderId}/cancel - Admin hủy đơn chưa giao (hoàn kho nếu đã trừ)
        /// </summary>
        [HttpPost("{orderId}/cancel")]
        public async Task<IActionResult> CancelOrder(string orderId, [FromQuery] string? adminUserId, [FromQuery] string? note)
        {
            try
            {
                var order = await _orderRepo.GetByIdAsync(orderId);
                if (order == null) return OrderNotFound();
                return ToResponse(await _workflow.CancelAsync(order, adminUserId, note, byCustomer: false));
            }
            catch (Exception ex)
            {
                return ServerError(ex, "Error cancelling order", "Đã xảy ra lỗi khi hủy đơn hàng");
            }
        }

        /// <summary>
        /// POST /api/admin/orders/{orderId}/refund - Admin hoàn/đổi trả
        /// </summary>
        [HttpPost("{orderId}/refund")]
        public async Task<IActionResult> RefundOrder(string orderId, [FromQuery] string? adminUserId, [FromQuery] string? note)
        {
            try
            {
                var order = await _orderRepo.GetByIdAsync(orderId);
                if (order == null) return OrderNotFound();
                return ToResponse(await _workflow.RefundAsync(order, adminUserId, note));
            }
            catch (Exception ex)
            {
                return ServerError(ex, "Error refunding order", "Đã xảy ra lỗi khi hoàn trả đơn hàng");
            }
        }
    }
}
