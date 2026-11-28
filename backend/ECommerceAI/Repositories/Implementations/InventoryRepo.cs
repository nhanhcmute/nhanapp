using MongoDB.Driver;
using MongoDB.Bson;
using ECommerceAI.Models.Product;
using ECommerceAI.DataAccess;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Repositories;

namespace ECommerceAI.Repositories.Implementations
{
    public class InventoryRepo : IInventoryRepo
    {
        private readonly IMongoCollection<inventory_movement_model> _movements;
        private readonly IMongoCollection<product_variant_model> _variants;
        // Dùng BsonDocument để chỉ đụng tới quantity/status, không phải load cả ảnh base64 của sản phẩm
        private readonly IMongoCollection<BsonDocument> _products;

        public InventoryRepo(MongoContext context)
        {
            _movements = context.Database.GetCollection<inventory_movement_model>("inventory_movements");
            _variants = context.Database.GetCollection<product_variant_model>("product_variants");
            _products = context.Database.GetCollection<BsonDocument>("products");
        }

        public async Task<inventory_movement_model> CreateMovementAsync(inventory_movement_model movement)
        {
            movement.CreatedAt = DateTime.UtcNow;
            await _movements.InsertOneAsync(movement);
            return movement;
        }

        public async Task<product_variant_model?> GetProductVariantByIdAsync(string id)
        {
            var filter = MongoFilterHelpers.ById<product_variant_model>(id);
            return await _variants.Find(filter).FirstOrDefaultAsync();
        }

        public async Task<Dictionary<string, product_variant_model>> GetVariantsByIdsAsync(IEnumerable<string> ids)
        {
            var result = new Dictionary<string, product_variant_model>();
            if (ids == null || !ids.Any()) return result;

            // Tách thành ObjectId và string thường, giống ProductRepo.GetByIdsAsync
            var objectIds = new List<ObjectId>();
            var stringIds = new List<string>();

            foreach (var id in ids.Distinct())
            {
                if (ObjectId.TryParse(id, out var parsedObjectId))
                {
                    objectIds.Add(parsedObjectId);
                }
                else
                {
                    stringIds.Add(id);
                }
            }

            var filters = new List<FilterDefinition<product_variant_model>>();
            if (objectIds.Any())
            {
                filters.Add(Builders<product_variant_model>.Filter.In("_id", objectIds));
            }
            if (stringIds.Any())
            {
                filters.Add(Builders<product_variant_model>.Filter.In("_id", stringIds));
            }

            if (filters.Any())
            {
                var combinedFilter = filters.Count == 1 ? filters[0] : Builders<product_variant_model>.Filter.Or(filters);
                var variants = await _variants.Find(combinedFilter).ToListAsync();

                foreach (var variant in variants)
                {
                    result[variant.Id] = variant;
                }
            }

            return result;
        }

        public async Task<product_variant_model> UpdateProductVariantAsync(string id, product_variant_model variant)
        {
            variant.UpdatedAt = DateTime.UtcNow;
            var filter = MongoFilterHelpers.ById<product_variant_model>(id);
            await _variants.ReplaceOneAsync(filter, variant);
            return variant;
        }

        public async Task<IEnumerable<inventory_movement_model>> GetMovementsByReferenceAsync(string referenceType, string referenceId)
        {
            var filter = Builders<inventory_movement_model>.Filter.Eq(m => m.ReferenceType, referenceType) &
                         Builders<inventory_movement_model>.Filter.Eq(m => m.ReferenceId, referenceId);
            return await _movements.Find(filter).ToListAsync();
        }

        public async Task<bool> TryDecrementVariantStockAsync(string variantId, int quantity)
        {
            // Điều kiện stock_quantity >= quantity nằm trong filter nên việc kiểm tra + trừ là 1 thao tác atomic
            var filter = MongoFilterHelpers.ById<product_variant_model>(variantId) &
                         Builders<product_variant_model>.Filter.Gte("stock_quantity", quantity);
            var update = Builders<product_variant_model>.Update
                .Inc("stock_quantity", -quantity)
                .Set("updated_at", DateTime.UtcNow);
            var result = await _variants.UpdateOneAsync(filter, update);
            return result.ModifiedCount > 0;
        }

        public async Task IncrementVariantStockAsync(string variantId, int quantity)
        {
            var filter = MongoFilterHelpers.ById<product_variant_model>(variantId);
            var update = Builders<product_variant_model>.Update
                .Inc("stock_quantity", quantity)
                .Set("updated_at", DateTime.UtcNow);
            await _variants.UpdateOneAsync(filter, update);
        }

        public async Task<bool> TryDecrementProductStockAsync(string productId, int quantity)
        {
            var filter = MongoFilterHelpers.ById<BsonDocument>(productId) &
                         Builders<BsonDocument>.Filter.Gte("quantity", quantity);
            var update = Builders<BsonDocument>.Update
                .Inc("quantity", -quantity)
                .Set("updatedAt", DateTime.UtcNow);
            var options = new FindOneAndUpdateOptions<BsonDocument>
            {
                ReturnDocument = ReturnDocument.After,
                Projection = new BsonDocument { { "quantity", 1 }, { "status", 1 } }
            };

            var after = await _products.FindOneAndUpdateAsync(filter, update, options);
            if (after == null) return false;

            // Bán hết thì chuyển sang "Hết hàng" (không đụng tới "Ngừng kinh doanh")
            if (after.TryGetValue("quantity", out var qty) && qty.IsNumeric && qty.ToInt32() <= 0)
            {
                await _products.UpdateOneAsync(
                    MongoFilterHelpers.ById<BsonDocument>(productId) & Builders<BsonDocument>.Filter.Eq("status", "Còn hàng"),
                    Builders<BsonDocument>.Update.Set("status", "Hết hàng"));
            }
            return true;
        }

        public async Task IncrementProductStockAsync(string productId, int quantity)
        {
            var filter = MongoFilterHelpers.ById<BsonDocument>(productId);
            var update = Builders<BsonDocument>.Update
                .Inc("quantity", quantity)
                .Set("updatedAt", DateTime.UtcNow);
            await _products.UpdateOneAsync(filter, update);

            // Có hàng trở lại thì mở bán lại
            await _products.UpdateOneAsync(
                filter & Builders<BsonDocument>.Filter.Eq("status", "Hết hàng") & Builders<BsonDocument>.Filter.Gt("quantity", 0),
                Builders<BsonDocument>.Update.Set("status", "Còn hàng"));
        }
    }
}

