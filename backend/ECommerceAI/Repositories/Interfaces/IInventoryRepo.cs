using ECommerceAI.Models.Product;

namespace ECommerceAI.Repositories.Interfaces
{
    public interface IInventoryRepo
    {
        Task<inventory_movement_model> CreateMovementAsync(inventory_movement_model movement);
        Task<product_variant_model?> GetProductVariantByIdAsync(string id);
        Task<Dictionary<string, product_variant_model>> GetVariantsByIdsAsync(IEnumerable<string> ids);
        Task<product_variant_model> UpdateProductVariantAsync(string id, product_variant_model variant);

        // Lấy các movement gắn với 1 chứng từ (VD: 1 đơn hàng) để biết đơn đã trừ kho hay chưa
        Task<IEnumerable<inventory_movement_model>> GetMovementsByReferenceAsync(string referenceType, string referenceId);

        // Trừ kho atomic: chỉ trừ khi còn đủ hàng, tránh 2 request cùng lúc làm tồn kho âm.
        // Trả về false nếu không đủ hàng / không tìm thấy.
        Task<bool> TryDecrementVariantStockAsync(string variantId, int quantity);
        Task<bool> TryDecrementProductStockAsync(string productId, int quantity);

        // Cộng lại kho (hủy / hoàn đơn)
        Task IncrementVariantStockAsync(string variantId, int quantity);
        Task IncrementProductStockAsync(string productId, int quantity);
    }
}
