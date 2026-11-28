using ECommerceAI.Models.Order;

namespace ECommerceAI.Services.Interfaces
{
    // Kết quả tạo link thanh toán MoMo
    public class MoMoCreateResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? PayUrl { get; set; }
        public string MoMoOrderId { get; set; } = string.Empty;
        public string RequestId { get; set; } = string.Empty;
        public long Amount { get; set; }
        public string RawRequest { get; set; } = string.Empty;
        public string RawResponse { get; set; } = string.Empty;
    }

    public interface IMoMoService
    {
        // Gọi API /v2/gateway/api/create của MoMo để lấy payUrl cho đơn hàng
        Task<MoMoCreateResult> CreatePaymentAsync(order_model order, string? redirectUrl);

        // Kiểm tra chữ ký của dữ liệu MoMo trả về (IPN hoặc query trên redirectUrl)
        bool VerifyResultSignature(IDictionary<string, string> fields);

        // orderId gửi MoMo có dạng "<OrderCode>_<timestamp>" (mỗi lần thanh toán phải là orderId mới),
        // hàm này lấy lại OrderCode của hệ thống
        string? ExtractOrderCode(string? moMoOrderId);

        // MoMo chỉ nhận số tiền nguyên (VND)
        long ToMoMoAmount(decimal amount);
    }
}
