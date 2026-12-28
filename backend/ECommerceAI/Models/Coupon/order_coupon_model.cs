using MongoDB.Bson;

using MongoDB.Bson.Serialization.Attributes;



namespace ECommerceAI.Models.Coupon

{

    public class order_coupon_model

    {

        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]

        public string Id { get; set; } = string.Empty;



        [BsonElement("order_id")]

        public string OrderId { get; set; } = string.Empty;



        [BsonElement("coupon_id")]

        public string CouponId { get; set; } = string.Empty;



        // Ai đã dùng, để giới hạn số lần dùng mỗi khách
        [BsonElement("customer_id")]
        [BsonIgnoreIfNull]
        public string? CustomerId { get; set; }

        [BsonElement("discount_amount")]

        public decimal DiscountAmount { get; set; }

    }

}



