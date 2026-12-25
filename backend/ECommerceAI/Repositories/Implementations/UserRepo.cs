using MongoDB.Driver;
using ECommerceAI.Models.User;
using ECommerceAI.DataAccess;
using ECommerceAI.Repositories.Interfaces;

namespace ECommerceAI.Repositories.Implementations
{
    public class UserRepo : IUserRepo
    {
        private readonly IMongoCollection<user_model> _users;

        public UserRepo(MongoContext context)
        {
            _users = context.Database.GetCollection<user_model>("users");
        }

        public async Task<user_model?> GetByUsernameAsync(string username)
        {
            return await _users.Find(u => u.Username == username).FirstOrDefaultAsync();
        }

        public async Task<user_model?> GetByEmailAsync(string email)
        {
            return await _users.Find(u => u.Email == email).FirstOrDefaultAsync();
        }

        public async Task<user_model?> GetByIdAsync(string id)
        {
            return await _users.Find(u => u.Id == id).FirstOrDefaultAsync();
        }

        public async Task<user_model> CreateAsync(user_model user)
        {
            user.CreatedAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;
            await _users.InsertOneAsync(user);
            return user;
        }

        public async Task<List<string>> GetCustomerIdsAsync()
        {
            var users = await _users.Find(u => u.Role != 1 && u.Role != 3).Project(u => u.Id).ToListAsync();
            return users.Where(id => !string.IsNullOrEmpty(id)).Select(id => id!).ToList();
        }

        public async Task<List<string>> GetNonAdminIdsAsync()
        {
            var ids = await _users.Find(u => u.Role != 1).Project(u => u.Id).ToListAsync();
            return ids.Where(id => !string.IsNullOrEmpty(id)).Select(id => id!).ToList();
        }

        public async Task<List<(string Id, DateTime CreatedAt)>> GetNonAdminJoinDatesAsync()
        {
            var rows = await _users.Find(u => u.Role != 1).Project(u => new { u.Id, u.CreatedAt }).ToListAsync();
            return rows.Where(r => !string.IsNullOrEmpty(r.Id)).Select(r => (r.Id!, r.CreatedAt)).ToList();
        }

        public async Task<List<user_model>> SearchCustomersAsync(string query, int limit)
        {
            var q = System.Text.RegularExpressions.Regex.Escape(query.Trim());
            var rx = new MongoDB.Bson.BsonRegularExpression(q, "i");
            var f = Builders<user_model>.Filter;
            var filter = f.Eq(u => u.Role, 2)
                & (f.Regex(u => u.Name, rx) | f.Regex(u => u.Username, rx) | f.Regex(u => u.Email, rx) | f.Regex(u => u.Phone, rx));
            return await _users.Find(filter).Limit(limit).ToListAsync();
        }

        public async Task<(List<user_model> Items, long Total)> ListAsync(string? keyword, int? role, int page, int pageSize)
        {
            var f = Builders<user_model>.Filter;
            var filter = f.Empty;
            if (role.HasValue) filter &= f.Eq(u => u.Role, role.Value);
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var rx = new MongoDB.Bson.BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(keyword.Trim()), "i");
                filter &= f.Regex(u => u.Name, rx) | f.Regex(u => u.Username, rx) | f.Regex(u => u.Email, rx) | f.Regex(u => u.Phone, rx);
            }
            var total = await _users.CountDocumentsAsync(filter);
            var items = await _users.Find(filter).SortByDescending(u => u.CreatedAt)
                .Skip((page - 1) * pageSize).Limit(pageSize).ToListAsync();
            return (items, total);
        }

        public async Task<bool> SetRoleAsync(string id, int role) =>
            (await _users.UpdateOneAsync(u => u.Id == id, Builders<user_model>.Update.Set(u => u.Role, role).Set(u => u.UpdatedAt, DateTime.UtcNow))).MatchedCount > 0;

        public async Task<bool> DeleteAsync(string id) =>
            (await _users.DeleteOneAsync(u => u.Id == id)).DeletedCount > 0;

        public async Task<List<user_model>> GetByIdsAsync(IEnumerable<string> ids)
        {
            var list = ids.Distinct().ToList();
            if (list.Count == 0) return new List<user_model>();
            return await _users.Find(Builders<user_model>.Filter.In(u => u.Id, list)).ToListAsync();
        }

        public async Task<long> CountCustomersAsync()
        {
            return await _users.CountDocumentsAsync(u => u.Role != 1);
        }

        public async Task<user_model> UpdateAsync(string id, user_model user)
        {
            user.UpdatedAt = DateTime.UtcNow;
            await _users.ReplaceOneAsync(u => u.Id == id, user);
            return user;
        }

        public async Task<bool> UpdatePasswordAsync(string username, string passwordHash)
        {
            var update = Builders<user_model>.Update
                .Set(u => u.Password, passwordHash)
                .Set(u => u.UpdatedAt, DateTime.UtcNow);

            var result = await _users.UpdateOneAsync(
                u => u.Username == username,
                update
            );

            return result.ModifiedCount > 0;
        }

        public async Task<bool> IsUsernameExistsAsync(string username)
        {
            var count = await _users.CountDocumentsAsync(u => u.Username == username);
            return count > 0;
        }

        public async Task<bool> IsEmailExistsAsync(string email)
        {
            var count = await _users.CountDocumentsAsync(u => u.Email == email);
            return count > 0;
        }

        public async Task<bool> UpdateLastLoginAsync(string id)
        {
            var update = Builders<user_model>.Update
                .Set(u => u.LastLogin, DateTime.UtcNow);

            var result = await _users.UpdateOneAsync(
                u => u.Id == id,
                update
            );

            return result.ModifiedCount > 0;
        }

        public async Task<user_model?> FindByIdAsync(string id, CancellationToken ct)
        {
            return await _users.Find(u => u.Id == id).FirstOrDefaultAsync(ct);
        }

        public async Task<user_model?> FindByUsernameAsync(string username, CancellationToken ct)
        {
            return await _users.Find(u => u.Username == username).FirstOrDefaultAsync(ct);
        }


    }
}

