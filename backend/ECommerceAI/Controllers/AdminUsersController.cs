using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using ECommerceAI.DataAccess;
using ECommerceAI.Models.Order;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services.Auth;

namespace ECommerceAI.Controllers
{
    /// <summary>Quản lý tài khoản người dùng cho admin (dữ liệu thật trong MongoDB, không trả mật khẩu)</summary>
    [ApiController]
    [Authorize(Roles = Roles.Admin)]
    [Route("api/admin/users")]
    public class AdminUsersController : ControllerBase
    {
        private readonly IUserRepo _users;
        private readonly IMongoCollection<order_model> _orders;
        public AdminUsersController(IUserRepo users, MongoContext mongo)
        {
            _users = users;
            _orders = mongo.Database.GetCollection<order_model>("orders");
        }

        /// <summary>
        /// Khách hàng kèm số đơn và tổng tiền thật từ đơn hàng.
        /// Số đơn = mọi đơn trừ đơn đã hủy / thanh toán lỗi; tổng tiền chỉ tính đơn đã hoàn thành.
        /// </summary>
        [HttpGet("~/api/admin/customers")]
        public async Task<IActionResult> Customers([FromQuery] string? keyword, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 50);
            var (users, total) = await _users.ListAsync(keyword, 2, page, pageSize);
            var ids = users.Select(u => u.Id!).ToList();
            var orders = ids.Count == 0
                ? new List<order_model>()
                : await _orders.Find(Builders<order_model>.Filter.In(o => o.CustomerId, ids)).SortByDescending(o => o.CreatedAt).ToListAsync();
            var byCustomer = orders.ToLookup(o => o.CustomerId);

            var items = users.Select(u =>
            {
                var mine = byCustomer[u.Id].ToList();
                var valid = mine.Where(o => o.Status != OrderStatus.CANCELLED && o.Status != OrderStatus.PAYMENT_FAILED).ToList();
                return new
                {
                    id = u.Id, name = u.Name, email = u.Email, phone = u.Phone, createdAt = u.CreatedAt,
                    orderCount = valid.Count,
                    completedCount = valid.Count(o => o.Status == OrderStatus.COMPLETED),
                    totalSpent = valid.Where(o => o.Status == OrderStatus.COMPLETED).Sum(o => o.TotalAmount),
                    lastOrderAt = mine.Select(o => (DateTime?)o.CreatedAt).FirstOrDefault(),
                    recentOrders = mine.Take(5).Select(o => new { code = o.OrderCode, status = o.Status.ToString(), amount = o.TotalAmount, createdAt = o.CreatedAt }),
                };
            }).ToList();

            return Ok(new
            {
                status = 200,
                message = "Success",
                data = new { items, page, totalCount = total, totalPages = (int)Math.Ceiling(total / (double)pageSize) },
            });
        }

        [HttpGet]
        public async Task<IActionResult> List([FromQuery] string? keyword, [FromQuery] int? role, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 50);
            var (items, total) = await _users.ListAsync(keyword, role, page, pageSize);
            return Ok(new
            {
                status = 200,
                message = "Success",
                data = new
                {
                    items = items.Select(u => new
                    {
                        id = u.Id, name = u.Name, username = u.Username, email = u.Email, phone = u.Phone,
                        role = u.Role, createdAt = u.CreatedAt, lastLogin = u.LastLogin,
                    }),
                    page,
                    totalCount = total,
                    totalPages = (int)Math.Ceiling(total / (double)pageSize),
                },
            });
        }

        public class SetRoleRequest { public int Role { get; set; } }

        [HttpPut("{id}/role")]
        public async Task<IActionResult> SetRole(string id, [FromBody] SetRoleRequest r)
        {
            if (r.Role is < 1 or > 3)
                return BadRequest(new { status = 400, message = "Vai trò không hợp lệ", data = (object?)null });
            if (id == User.UserId())
                return BadRequest(new { status = 400, message = "Không thể đổi vai trò của chính bạn", data = (object?)null });
            var ok = await _users.SetRoleAsync(id, r.Role);
            return ok
                ? Ok(new { status = 200, message = "Đã cập nhật vai trò", data = (object?)null })
                : NotFound(new { status = 404, message = "Không tìm thấy người dùng", data = (object?)null });
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id)
        {
            if (id == User.UserId())
                return BadRequest(new { status = 400, message = "Không thể xóa chính bạn", data = (object?)null });
            var target = await _users.GetByIdAsync(id);
            if (target == null) return NotFound(new { status = 404, message = "Không tìm thấy người dùng", data = (object?)null });
            if (target.Role == 1)
                return BadRequest(new { status = 400, message = "Hãy hạ vai trò admin trước khi xóa tài khoản", data = (object?)null });
            await _users.DeleteAsync(id);
            return Ok(new { status = 200, message = "Đã xóa người dùng", data = (object?)null });
        }
    }
}
