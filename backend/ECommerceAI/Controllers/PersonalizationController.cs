using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ECommerceAI.DTOs.Engagement;
using ECommerceAI.Models.Engagement;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services;
using ECommerceAI.Services.Implementations;
using ECommerceAI.Services.Interfaces;

namespace ECommerceAI.Controllers
{
    /// <summary>Gợi ý sản phẩm / giống thú cưng theo loài khách đang nuôi hoặc đã mua (chó thì gợi ý đồ cho chó)</summary>
    [ApiController]
    [Route("api/recommendations")]
    public class RecommendationController : ControllerBase
    {
        private readonly IPersonalizationService _personalization;
        private readonly IProductRepo _products;
        private readonly IDogRepo _dogs;
        private readonly ICatRepo _cats;
        private readonly ILogger<RecommendationController> _logger;

        public RecommendationController(IPersonalizationService personalization, IProductRepo products, IDogRepo dogs, ICatRepo cats, ILogger<RecommendationController> logger)
        { _personalization = personalization; _products = products; _dogs = dogs; _cats = cats; _logger = logger; }

        /// <param name="petType">Gợi ý từ những gì khách vừa xem (frontend nhớ trong phiên)</param>
        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] int limit = 8, [FromQuery] string? petType = null)
        {
            limit = Math.Clamp(limit, 1, 24);
            if (petType != "Chó" && petType != "Mèo") petType = null;

            var pref = await _personalization.GetPreferenceAsync(User.UserId(), petType);

            var picked = new List<ECommerceAI.Models.Product.product_model>();
            var seen = new HashSet<string>();
            void Add(IEnumerable<ECommerceAI.Models.Product.product_model> items)
            {
                foreach (var p in items)
                    if (p.Status == "Còn hàng" && seen.Add(p.Id)) picked.Add(p);
            }

            // Ưu tiên nhóm hàng khách hay mua (đồ ăn mua lặp lại), rồi đến phần còn lại của đúng loài
            foreach (var category in pref.TopCategories)
                Add((await _products.GetPagedAsync(1, limit, pref.PetType, category)).Data);
            Add((await _products.GetPagedAsync(1, limit * 3, pref.PetType)).Data);

            var products = picked.Take(limit).ToList();

            // Giống cùng loài để khách khám phá thêm
            var breeds = new List<object>();
            var rng = new Random();
            if (pref.PetType != "Mèo")
            {
                var dogs = (await _dogs.GetAllAsync()).Where(d => !string.IsNullOrEmpty(d.Image)).OrderBy(_ => rng.Next()).Take(4);
                breeds.AddRange(dogs.Select(d => new { kind = "dog", id = d.DogId.ToString(), name = d.Name, temperament = d.Temperament, image = d.Image }));
            }
            if (pref.PetType != "Chó")
            {
                var cats = (await _cats.GetAllAsync()).OrderBy(_ => rng.Next()).Take(4);
                breeds.AddRange(cats.Select(c => new
                {
                    kind = "cat", id = c.CatId, name = c.Name, temperament = c.Temperament,
                    image = !string.IsNullOrEmpty(c.ImageData) ? c.ImageData : $"https://cdn2.thecatapi.com/images/{c.ReferenceImageId}.jpg",
                }));
            }

            return Ok(new
            {
                status = 200, message = "Success",
                data = new { petType = pref.PetType, reason = pref.Reason, personalized = pref.Reason != "none", products, breeds, topCategories = pref.TopCategories },
            });
        }
    }

    [ApiController]
    [Authorize]
    [Route("api/wishlist")]
    public class WishlistController : ControllerBase
    {
        private readonly IWishlistRepo _wishlist;
        private readonly IProductRepo _products;
        public WishlistController(IWishlistRepo wishlist, IProductRepo products) { _wishlist = wishlist; _products = products; }

        [HttpGet]
        public async Task<IActionResult> List()
        {
            var items = await _wishlist.GetByUserAsync(User.UserId()!);
            var products = (await _products.GetListByIdsAsync(items.Select(i => i.ProductId))).ToDictionary(p => p.Id);
            // Sản phẩm đã bị xóa khỏi shop thì không hiện nữa
            var data = items.Where(i => products.ContainsKey(i.ProductId))
                .Select(i => new { addedAt = i.CreatedAt, priceAtAdd = i.PriceAtAdd, product = products[i.ProductId] });
            return Ok(new { status = 200, message = "Success", data });
        }

        /// <summary>Chỉ danh sách id, để tô trái tim ở các thẻ sản phẩm</summary>
        [HttpGet("ids")]
        public async Task<IActionResult> Ids() =>
            Ok(new { status = 200, message = "Success", data = (await _wishlist.GetByUserAsync(User.UserId()!)).Select(i => i.ProductId) });

        [HttpPost]
        public async Task<IActionResult> Add([FromBody] WishlistRequest r)
        {
            var product = string.IsNullOrWhiteSpace(r.ProductId) ? null : (await _products.GetListByIdsAsync(new[] { r.ProductId })).FirstOrDefault();
            if (product == null) return NotFound(new { status = 404, message = "Không tìm thấy sản phẩm", data = (object?)null });
            var added = await _wishlist.AddAsync(new wishlist_item_model { UserId = User.UserId()!, ProductId = product.Id, PriceAtAdd = product.BasePrice });
            return Ok(new { status = 200, message = added ? "Đã thêm vào yêu thích" : "Sản phẩm đã có trong yêu thích", data = (object?)null });
        }

        [HttpDelete("{productId}")]
        public async Task<IActionResult> Remove(string productId)
        {
            await _wishlist.RemoveAsync(User.UserId()!, productId);
            return Ok(new { status = 200, message = "Đã bỏ khỏi yêu thích", data = (object?)null });
        }
    }

    [ApiController]
    [Authorize]
    [Route("api/loyalty")]
    public class LoyaltyController : ControllerBase
    {
        private readonly ILoyaltyRepo _repo;
        private readonly ILoyaltyService _service;
        public LoyaltyController(ILoyaltyRepo repo, ILoyaltyService service) { _repo = repo; _service = service; }

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var userId = User.UserId()!;
            var account = await _repo.GetAccountAsync(userId);
            var rank = LoyaltyRules.RankFor(account.LifetimePoints);
            var history = await _repo.GetHistoryAsync(userId, 20);
            return Ok(new
            {
                status = 200, message = "Success",
                data = new
                {
                    points = account.Points,
                    lifetimePoints = account.LifetimePoints,
                    rank = rank.Name,
                    multiplier = rank.Multiplier,
                    nextRank = rank.NextName,
                    nextRankAt = rank.NextAt,
                    ranks = LoyaltyRules.Ranks.Select(r => new { name = r.Name, from = r.From, multiplier = r.Multiplier }),
                    rewards = LoyaltyRules.Rewards,
                    history = history.Select(h => new { delta = h.Delta, reason = h.Reason, createdAt = h.CreatedAt }),
                },
            });
        }

        [HttpPost("redeem")]
        public async Task<IActionResult> Redeem([FromBody] RedeemRequest r)
        {
            var code = await _service.RedeemAsync(User.UserId()!, r.RewardId);
            if (code == null)
                return BadRequest(new { status = 400, message = "Không đủ điểm hoặc quà không hợp lệ", data = (object?)null });
            return Ok(new { status = 200, message = "Đổi quà thành công! Voucher đã nằm trong ví của bạn", data = new { code } });
        }
    }
}
