using Microsoft.Extensions.Caching.Memory;
using ECommerceAI.Models.Order;
using ECommerceAI.Models.Payment;
using ECommerceAI.Models.Product;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Services.Implementations
{
    public class OrderWorkflowService : IOrderWorkflowService
    {
        private const string ProductsCacheKey = "products_all";
        private const string OrderReference = "order";

        private readonly IOrderRepo _orderRepo;
        private readonly IPaymentRepo _paymentRepo;
        private readonly IInventoryRepo _inventoryRepo;
        private readonly INotificationService _notificationService;
        private readonly IMemoryCache _cache;
        private readonly ILogger<OrderWorkflowService> _logger;
        private readonly ILoyaltyService _loyalty;

        public OrderWorkflowService(
            IOrderRepo orderRepo,
            IPaymentRepo paymentRepo,
            IInventoryRepo inventoryRepo,
            INotificationService notificationService,
            IMemoryCache cache,
            ILoyaltyService loyalty,
            ILogger<OrderWorkflowService> logger)
        {
            _orderRepo = orderRepo;
            _paymentRepo = paymentRepo;
            _inventoryRepo = inventoryRepo;
            _notificationService = notificationService;
            _cache = cache;
            _loyalty = loyalty;
            _logger = logger;
        }

        public static string GetStatusVietnameseName(OrderStatus status) => status switch
        {
            OrderStatus.PENDING_PAYMENT => "Chờ thanh toán",
            OrderStatus.PENDING_CONFIRM => "Chờ xác nhận",
            OrderStatus.PAID => "Đã thanh toán",
            OrderStatus.PROCESSING => "Chờ lấy hàng",
            OrderStatus.SHIPPING => "Chờ giao hàng",
            OrderStatus.COMPLETED => "Hoàn thành",
            OrderStatus.CANCELLED => "Đã hủy",
            OrderStatus.PAYMENT_FAILED => "Thanh toán thất bại",
            _ => status.ToString()
        };

        private static bool IsCod(order_model order) =>
            string.Equals(order.PaymentMethod, "COD", StringComparison.OrdinalIgnoreCase);

        // ===================== TỒN KHO =====================

        // Đơn đã trừ kho khi tổng movement của đơn < 0. Dựa vào movement (thay vì trạng thái)
        // nên gọi lại nhiều lần không bị trừ 2 lần, kể cả khi đơn quay về PENDING_CONFIRM sau khi giao thất bại.
        private async Task<bool> IsStockDeductedAsync(string orderId)
        {
            var movements = await _inventoryRepo.GetMovementsByReferenceAsync(OrderReference, orderId);
            return movements.Sum(m => m.ChangeQuantity) < 0;
        }

        public async Task<string?> DeductStockAsync(order_model order)
        {
            if (await IsStockDeductedAsync(order.Id)) return null;

            var items = (await _orderRepo.GetOrderItemsAsync(order.Id)).ToList();
            var deducted = new List<order_item_model>();

            foreach (var item in items)
            {
                var ok = !string.IsNullOrEmpty(item.ProductVariantId)
                    ? await _inventoryRepo.TryDecrementVariantStockAsync(item.ProductVariantId, item.Quantity)
                    : await _inventoryRepo.TryDecrementProductStockAsync(item.ProductId, item.Quantity);

                if (!ok)
                {
                    // Không đủ hàng: trả lại những món đã trừ để không bị lệch kho
                    foreach (var done in deducted)
                    {
                        await IncrementItemAsync(done);
                    }
                    if (deducted.Count > 0) _cache.Remove(ProductsCacheKey);
                    return $"Sản phẩm \"{item.ProductName}\" không đủ hàng trong kho (cần {item.Quantity})";
                }
                deducted.Add(item);
            }

            foreach (var item in deducted)
            {
                await _inventoryRepo.CreateMovementAsync(new inventory_movement_model
                {
                    ProductVariantId = item.ProductVariantId ?? string.Empty,
                    ProductId = item.ProductId,
                    ChangeQuantity = -item.Quantity,
                    Reason = "order_created",
                    ReferenceType = OrderReference,
                    ReferenceId = order.Id
                });
            }

            _cache.Remove(ProductsCacheKey);
            return null;
        }

        public async Task RestoreStockAsync(order_model order, string reason)
        {
            if (!await IsStockDeductedAsync(order.Id)) return;

            var items = await _orderRepo.GetOrderItemsAsync(order.Id);
            foreach (var item in items)
            {
                await IncrementItemAsync(item);
                await _inventoryRepo.CreateMovementAsync(new inventory_movement_model
                {
                    ProductVariantId = item.ProductVariantId ?? string.Empty,
                    ProductId = item.ProductId,
                    ChangeQuantity = item.Quantity,
                    Reason = reason,
                    ReferenceType = OrderReference,
                    ReferenceId = order.Id
                });
            }

            _cache.Remove(ProductsCacheKey);
        }

        private Task IncrementItemAsync(order_item_model item) =>
            !string.IsNullOrEmpty(item.ProductVariantId)
                ? _inventoryRepo.IncrementVariantStockAsync(item.ProductVariantId, item.Quantity)
                : _inventoryRepo.IncrementProductStockAsync(item.ProductId, item.Quantity);

        // ===================== THANH TOÁN =====================

        private async Task SetPaymentRecordAsync(order_model order, PaymentTransactionStatus status, bool createIfMissing)
        {
            var payment = await _paymentRepo.GetByOrderIdAsync(order.Id);
            if (payment == null)
            {
                if (!createIfMissing) return;
                await _paymentRepo.CreateAsync(new payment_model
                {
                    OrderId = order.Id,
                    Provider = IsCod(order) ? "INTERNAL_COD" : order.PaymentMethod.ToUpper(),
                    Status = status,
                    Amount = order.TotalAmount,
                    Currency = "VND"
                });
                return;
            }

            payment.Status = status;
            payment.UpdatedAt = DateTime.UtcNow;
            await _paymentRepo.UpdateAsync(payment.Id, payment);
        }

        // Hủy/hoàn đơn: tiền đã thu thì chuyển sang hoàn tiền, chưa thu thì đóng giao dịch đang chờ
        private async Task SettlePaymentOnCancelAsync(order_model order)
        {
            if (order.PaymentStatus == PaymentStatus.PAID)
            {
                order.PaymentStatus = PaymentStatus.REFUNDED;
                await SetPaymentRecordAsync(order, PaymentTransactionStatus.REFUNDED, createIfMissing: false);
                // TODO: gọi API hoàn tiền của cổng thanh toán khi tích hợp thật
                return;
            }

            var payment = await _paymentRepo.GetByOrderIdAsync(order.Id);
            if (payment != null && payment.Status == PaymentTransactionStatus.PENDING)
            {
                payment.Status = PaymentTransactionStatus.FAILED;
                payment.UpdatedAt = DateTime.UtcNow;
                await _paymentRepo.UpdateAsync(payment.Id, payment);
            }
        }

        // ===================== LƯU + LOG + THÔNG BÁO =====================

        public async Task SaveWithLogAsync(order_model order, OrderStatus? oldStatus, string? userId, string? note, string title, string message)
        {
            order.UpdatedAt = DateTime.UtcNow;
            await _orderRepo.UpdateAsync(order.Id, order);

            await _orderRepo.AddStatusLogAsync(new order_status_log_model
            {
                OrderId = order.Id,
                OldStatus = oldStatus,
                NewStatus = order.Status,
                ChangedByUserId = userId,
                Note = note
            });

            // Đơn của khách vãng lai không có customer_id thì không có ai để thông báo
            if (!string.IsNullOrEmpty(order.CustomerId))
            {
                await _notificationService.CreateNotificationAsync(
                    order.CustomerId, title, message, "ORDER_STATUS", $"/orders/{order.Id}");
            }
        }

        // ===================== CÁC THAO TÁC =====================

        public async Task<OrderActionResult> ConfirmAsync(order_model order, string? userId, string? note = null)
        {
            // PAID: đơn online đã thanh toán, admin xác nhận để chuẩn bị hàng
            if (order.Status != OrderStatus.PENDING_CONFIRM && order.Status != OrderStatus.PAID)
            {
                return OrderActionResult.Fail($"Không thể xác nhận đơn đang ở trạng thái \"{GetStatusVietnameseName(order.Status)}\"");
            }

            var stockError = await DeductStockAsync(order);
            if (stockError != null) return OrderActionResult.Fail(stockError);

            if (IsCod(order))
            {
                var existing = await _paymentRepo.GetByOrderIdAsync(order.Id);
                if (existing == null)
                {
                    await SetPaymentRecordAsync(order, PaymentTransactionStatus.PENDING, createIfMissing: true);
                }
            }

            var oldStatus = order.Status;
            order.Status = OrderStatus.PROCESSING;
            if (!string.IsNullOrEmpty(note)) order.AdminNote = note;

            await SaveWithLogAsync(order, oldStatus, userId, note ?? "Admin xác nhận đơn hàng",
                "Đơn hàng đã xác nhận",
                $"Đơn hàng #{order.OrderCode} đã được xác nhận và đang được chuẩn bị.");
            return OrderActionResult.Ok(order, "Xác nhận đơn hàng thành công");
        }

        public async Task<OrderActionResult> MarkPaidAsync(order_model order, string? userId, string? note = null, bool requireStock = true)
        {
            if (IsCod(order))
            {
                return OrderActionResult.Fail("Đơn COD được thu tiền khi giao hàng thành công");
            }
            if (order.Status != OrderStatus.PENDING_PAYMENT && order.Status != OrderStatus.PAYMENT_FAILED)
            {
                return OrderActionResult.Fail($"Không thể ghi nhận thanh toán cho đơn đang ở trạng thái \"{GetStatusVietnameseName(order.Status)}\"");
            }

            var stockError = await DeductStockAsync(order);
            if (stockError != null)
            {
                if (requireStock) return OrderActionResult.Fail(stockError);
                // Webhook: tiền đã vào thì vẫn phải ghi nhận PAID, để admin xử lý thiếu hàng
                order.AdminNote = $"[Cảnh báo] Đã thanh toán nhưng thiếu hàng: {stockError}";
                _logger.LogWarning("Order {OrderId} paid but stock insufficient: {Error}", order.Id, stockError);
            }

            await SetPaymentRecordAsync(order, PaymentTransactionStatus.SUCCESS, createIfMissing: true);

            var oldStatus = order.Status;
            order.Status = OrderStatus.PAID;
            order.PaymentStatus = PaymentStatus.PAID;

            await SaveWithLogAsync(order, oldStatus, userId, note ?? "Ghi nhận thanh toán thành công",
                "Thanh toán thành công",
                $"Đơn hàng #{order.OrderCode} đã được thanh toán thành công.");
            return OrderActionResult.Ok(order, "Ghi nhận thanh toán thành công");
        }

        public async Task<OrderActionResult> ShipAsync(order_model order, string? userId, string? note = null)
        {
            if (order.Status != OrderStatus.PROCESSING && order.Status != OrderStatus.PAID)
            {
                return OrderActionResult.Fail("Đơn hàng không ở trạng thái có thể giao hàng (cần xác nhận đơn trước)");
            }

            // Đơn PAID có thể đi thẳng sang giao, vẫn gọi trừ kho (idempotent) phòng khi lúc thanh toán bị thiếu hàng
            var stockError = await DeductStockAsync(order);
            if (stockError != null) return OrderActionResult.Fail(stockError);

            var oldStatus = order.Status;
            order.Status = OrderStatus.SHIPPING;

            await SaveWithLogAsync(order, oldStatus, userId, note ?? "Đơn hàng đã được giao cho đơn vị vận chuyển",
                "Đơn hàng đang giao",
                $"Đơn hàng #{order.OrderCode} đã được bàn giao cho đơn vị vận chuyển.");
            return OrderActionResult.Ok(order, "Cập nhật trạng thái giao hàng thành công");
        }

        public async Task<OrderActionResult> CompleteAsync(order_model order, string? userId, string? note = null)
        {
            if (order.Status != OrderStatus.SHIPPING)
            {
                return OrderActionResult.Fail("Đơn hàng không ở trạng thái đang giao");
            }

            // COD thu tiền lúc giao; đơn online đã PAID từ trước
            if (order.PaymentStatus != PaymentStatus.PAID)
            {
                order.PaymentStatus = PaymentStatus.PAID;
                await SetPaymentRecordAsync(order, PaymentTransactionStatus.SUCCESS, createIfMissing: true);
            }

            var oldStatus = order.Status;
            order.Status = OrderStatus.COMPLETED;

            await SaveWithLogAsync(order, oldStatus, userId, note ?? "Đơn hàng đã hoàn tất",
                "Đơn hàng hoàn tất",
                $"Đơn hàng #{order.OrderCode} đã giao thành công. Cảm ơn bạn đã mua sắm!");
            // Tích điểm thưởng (idempotent theo id đơn nên hoàn thành lại cũng không cộng trùng)
            await _loyalty.AwardOrderAsync(order);
            return OrderActionResult.Ok(order, "Hoàn tất đơn hàng thành công");
        }

        public async Task<OrderActionResult> CancelAsync(order_model order, string? userId, string? note, bool byCustomer)
        {
            // Khách chỉ được hủy khi shop chưa chuẩn bị hàng; admin được hủy cả khi đang chuẩn bị
            var allowed = byCustomer
                ? new[] { OrderStatus.PENDING_PAYMENT, OrderStatus.PENDING_CONFIRM, OrderStatus.PAID }
                : new[] { OrderStatus.PENDING_PAYMENT, OrderStatus.PENDING_CONFIRM, OrderStatus.PAID, OrderStatus.PROCESSING, OrderStatus.PAYMENT_FAILED };

            if (!allowed.Contains(order.Status))
            {
                return OrderActionResult.Fail(order.Status == OrderStatus.SHIPPING || order.Status == OrderStatus.COMPLETED
                    ? "Đơn đang giao hoặc đã giao, hãy dùng chức năng hoàn trả"
                    : "Không thể hủy đơn hàng ở trạng thái này");
            }

            await RestoreStockAsync(order, "order_cancelled");
            await SettlePaymentOnCancelAsync(order);

            var oldStatus = order.Status;
            order.Status = OrderStatus.CANCELLED;
            if (!byCustomer && !string.IsNullOrEmpty(note)) order.AdminNote = note;

            var refundText = order.PaymentStatus == PaymentStatus.REFUNDED ? " Số tiền đã thanh toán sẽ được hoàn lại." : "";
            await SaveWithLogAsync(order, oldStatus, userId,
                note ?? (byCustomer ? "Khách hàng yêu cầu hủy" : "Admin hủy đơn hàng"),
                "Đơn hàng đã hủy",
                $"Đơn hàng #{order.OrderCode} đã được hủy.{refundText}");
            return OrderActionResult.Ok(order, "Hủy đơn hàng thành công");
        }

        public async Task<OrderActionResult> RefundAsync(order_model order, string? userId, string? note)
        {
            if (order.Status != OrderStatus.COMPLETED && order.Status != OrderStatus.SHIPPING)
            {
                return OrderActionResult.Fail("Chỉ có thể hoàn trả đơn hàng đã hoàn tất hoặc đang giao");
            }

            await RestoreStockAsync(order, "order_refunded");
            await SettlePaymentOnCancelAsync(order);

            var oldStatus = order.Status;
            order.Status = OrderStatus.CANCELLED;
            order.AdminNote = string.IsNullOrEmpty(note) ? "Đơn hàng đã được hoàn trả" : note;

            await SaveWithLogAsync(order, oldStatus, userId, $"Hoàn trả đơn hàng: {note ?? ""}",
                "Đơn hàng đã hoàn trả",
                $"Đơn hàng #{order.OrderCode} đã được hoàn trả. {note}".Trim());
            return OrderActionResult.Ok(order, "Hoàn trả đơn hàng thành công");
        }

        public Task<OrderActionResult> ChangeStatusAsync(order_model order, OrderStatus target, string? userId, string? note)
        {
            if (order.Status == target)
            {
                return Task.FromResult(OrderActionResult.Fail("Đơn hàng đã ở trạng thái này"));
            }

            return target switch
            {
                OrderStatus.PROCESSING => ConfirmAsync(order, userId, note),
                OrderStatus.PAID => MarkPaidAsync(order, userId, note),
                OrderStatus.SHIPPING => ShipAsync(order, userId, note),
                OrderStatus.COMPLETED => CompleteAsync(order, userId, note),
                OrderStatus.CANCELLED => order.Status == OrderStatus.SHIPPING || order.Status == OrderStatus.COMPLETED
                    ? RefundAsync(order, userId, note)
                    : CancelAsync(order, userId, note, byCustomer: false),
                _ => Task.FromResult(OrderActionResult.Fail(
                    $"Không thể chuyển đơn sang \"{GetStatusVietnameseName(target)}\" thủ công"))
            };
        }
    }
}
