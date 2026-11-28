using ECommerceAI.Models.Order;

namespace ECommerceAI.Services.Interfaces
{
    // Kết quả của 1 thao tác đổi trạng thái đơn, để controller trả response đúng format
    public class OrderActionResult
    {
        public bool Success { get; set; }
        public int StatusCode { get; set; } = 200;
        public string Message { get; set; } = string.Empty;
        public order_model? Order { get; set; }

        public static OrderActionResult Ok(order_model order, string message) =>
            new OrderActionResult { Success = true, StatusCode = 200, Message = message, Order = order };

        public static OrderActionResult Fail(string message, int statusCode = 400) =>
            new OrderActionResult { Success = false, StatusCode = statusCode, Message = message };
    }

    // Gom toàn bộ luồng đổi trạng thái đơn (admin, shipper, khách, webhook) về 1 chỗ
    // để mọi đường đi đều trừ/hoàn kho, cập nhật payment, ghi log và gửi thông báo giống nhau.
    public interface IOrderWorkflowService
    {
        // Trừ kho cho đơn (idempotent). Trả về null nếu OK, ngược lại là thông báo lỗi.
        Task<string?> DeductStockAsync(order_model order);

        // Hoàn kho cho đơn nếu đơn đã từng bị trừ kho (idempotent).
        Task RestoreStockAsync(order_model order, string reason);

        Task<OrderActionResult> ConfirmAsync(order_model order, string? userId, string? note = null);
        Task<OrderActionResult> MarkPaidAsync(order_model order, string? userId, string? note = null, bool requireStock = true);
        Task<OrderActionResult> ShipAsync(order_model order, string? userId, string? note = null);
        Task<OrderActionResult> CompleteAsync(order_model order, string? userId, string? note = null);
        Task<OrderActionResult> CancelAsync(order_model order, string? userId, string? note, bool byCustomer);
        Task<OrderActionResult> RefundAsync(order_model order, string? userId, string? note);

        // Dùng cho PATCH của admin: chọn đúng thao tác theo trạng thái đích
        Task<OrderActionResult> ChangeStatusAsync(order_model order, OrderStatus target, string? userId, string? note);

        // Lưu đơn + ghi order_status_logs + tạo notification cho khách
        Task SaveWithLogAsync(order_model order, OrderStatus? oldStatus, string? userId, string? note, string title, string message);
    }
}
