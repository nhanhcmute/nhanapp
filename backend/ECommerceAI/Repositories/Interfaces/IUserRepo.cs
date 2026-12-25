using ECommerceAI.Models.User;

namespace ECommerceAI.Repositories.Interfaces
{
    public interface IUserRepo
    {
        Task<user_model?> GetByUsernameAsync(string username);
        Task<user_model?> GetByEmailAsync(string email);
        Task<user_model?> GetByIdAsync(string id);
        Task<user_model> CreateAsync(user_model user);
        Task<user_model> UpdateAsync(string id, user_model user);
        Task<bool> UpdatePasswordAsync(string username, string passwordHash);
        Task<bool> IsUsernameExistsAsync(string username);
        Task<bool> IsEmailExistsAsync(string email);
        Task<bool> UpdateLastLoginAsync(string id);


        Task<user_model?> FindByIdAsync(string id, CancellationToken ct);
        Task<user_model?> FindByUsernameAsync(string username, CancellationToken ct);

        // Đếm số khách hàng (role != 1, tức không tính tài khoản admin)
        Task<long> CountCustomersAsync();
        Task<List<string>> GetCustomerIdsAsync();
        /// <summary>Mọi tài khoản trừ quản trị viên (khách hàng và shipper) - dùng khi gửi thông báo cho "tất cả"</summary>
        Task<List<string>> GetNonAdminIdsAsync();
        /// <summary>Id và ngày tạo của mọi tài khoản trừ admin (để chia nhóm khách mới / lâu năm)</summary>
        Task<List<(string Id, DateTime CreatedAt)>> GetNonAdminJoinDatesAsync();
        Task<List<user_model>> SearchCustomersAsync(string query, int limit);
        Task<List<user_model>> GetByIdsAsync(IEnumerable<string> ids);
        /// <summary>Danh sách người dùng cho trang quản trị (lọc theo vai trò, tìm theo tên/tài khoản/email/sđt)</summary>
        Task<(List<user_model> Items, long Total)> ListAsync(string? keyword, int? role, int page, int pageSize);
        Task<bool> SetRoleAsync(string id, int role);
        Task<bool> DeleteAsync(string id);


    }
}

