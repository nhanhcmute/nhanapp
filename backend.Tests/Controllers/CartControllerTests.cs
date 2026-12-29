using backend.Tests.Support;
using ECommerceAI.Controllers;
using ECommerceAI.DTOs.Cart;
using ECommerceAI.Models.Cart;
using ECommerceAI.Models.Product;
using ECommerceAI.Repositories.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using static backend.Tests.Support.TestHelpers;

namespace backend.Tests.Controllers
{
    public class CartControllerTests
    {
        private readonly Mock<ICartRepo> _carts = new();
        private readonly Mock<IProductRepo> _products = new();
        private readonly Mock<IInventoryRepo> _inventory = new();
        private readonly cart_model _cart = new() { Id = "c1", CustomerId = "bob" };
        private readonly List<cart_item_model> _items = new();

        public CartControllerTests()
        {
            _carts.Setup(r => r.FindActiveCartAsync("bob", null)).ReturnsAsync(_cart);
            _carts.Setup(r => r.GetOrCreateActiveCartAsync("bob", null)).ReturnsAsync(_cart);
            _carts.Setup(r => r.GetCartItemsAsync("c1")).ReturnsAsync(() => _items);
            _carts.Setup(r => r.AddCartItemAsync(It.IsAny<cart_item_model>())).ReturnsAsync((cart_item_model i) => i);
            _carts.Setup(r => r.UpdateCartItemAsync(It.IsAny<string>(), It.IsAny<cart_item_model>()))
                .ReturnsAsync((string _, cart_item_model i) => i);
        }

        private CartController Carts() => new CartController(
            _carts.Object, _products.Object, _inventory.Object, NullLogger<CartController>.Instance).As(User("bob"));

        private void Product(string price = "", decimal basePrice = 0, int stock = 10, string? status = null)
        {
            var product = new product_model { Id = "p1", Name = "Hạt", Price = price, BasePrice = basePrice, Quantity = stock };
            if (status != null) product.Status = status;
            _products.Setup(r => r.GetByIdAsync("p1")).ReturnsAsync(product);
        }

        private Task<ApiResult> Add(int quantity = 1, string productId = "p1") =>
            Carts().AddCartItem(new AddCartItemRequest { ProductId = productId, Quantity = quantity }, null, null).Read();

        [Theory]
        [InlineData("550k", 550000)]
        [InlineData("550.000", 550000)]
        [InlineData("1,250,000 VND", 1250000)]
        [InlineData("99000đ", 99000)]
        public async Task Unit_price_is_parsed_from_the_price_text(string text, int expected)
        {
            Product(price: text);

            var result = await Add();

            Assert.Equal(200, result.Status);
            Assert.Equal(expected, result.Data.GetProperty("unitPrice").GetDecimal());
        }

        [Fact]
        public async Task Base_price_wins_over_price_text()
        {
            Product(price: "1k", basePrice: 70000);

            var result = await Add();

            Assert.Equal(70000, result.Data.GetProperty("unitPrice").GetDecimal());
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        public async Task Quantity_must_be_positive(int quantity) => Assert.Equal(400, (await Add(quantity)).Status);

        [Fact]
        public async Task Unknown_product_is_not_found() => Assert.Equal(404, (await Add(productId: "nope")).Status);

        [Fact]
        public async Task Product_without_a_price_is_rejected()
        {
            Product(price: "liên hệ");

            Assert.Equal(400, (await Add()).Status);
        }

        [Fact]
        public async Task Discontinued_product_is_rejected()
        {
            Product(basePrice: 1000, status: "Ngừng kinh doanh");

            Assert.Equal(400, (await Add()).Status);
        }

        [Fact]
        public async Task Stock_is_checked_against_the_total_already_in_the_cart()
        {
            Product(basePrice: 1000, stock: 3);
            _items.Add(new cart_item_model { Id = "i1", CartId = "c1", ProductId = "p1", Quantity = 2 });

            Assert.Equal(400, (await Add(2)).Status);
            Assert.Equal(200, (await Add(1)).Status);
            Assert.Equal(3, _items[0].Quantity);
        }

        [Fact]
        public async Task Cart_total_is_the_sum_of_the_lines()
        {
            _items.Add(new cart_item_model { Id = "i1", CartId = "c1", ProductId = "p1", Quantity = 2, UnitPrice = 50000 });
            _items.Add(new cart_item_model { Id = "i2", CartId = "c1", ProductId = "p2", Quantity = 1, UnitPrice = 30000 });
            _products.Setup(r => r.GetByIdsAsync(It.IsAny<IEnumerable<string>>()))
                .ReturnsAsync(new Dictionary<string, product_model> { ["p1"] = new() { Id = "p1", Name = "Hạt" } });

            var result = await Carts().GetCart(null, null).Read();

            Assert.Equal(130000, result.Data.GetProperty("totalAmount").GetDecimal());
        }

        [Fact]
        public async Task Item_in_someone_elses_cart_cannot_be_changed_or_deleted()
        {
            _carts.Setup(r => r.GetCartItemByIdAsync("x")).ReturnsAsync(new cart_item_model { Id = "x", CartId = "other", ProductId = "p1" });

            Assert.Equal(404, (await Carts().UpdateCartItem("x", new UpdateCartItemRequest { Quantity = 2 }, null).Read()).Status);
            Assert.Equal(404, (await Carts().DeleteCartItem("x", null).Read()).Status);
            _carts.Verify(r => r.DeleteCartItemAsync(It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task Update_cannot_exceed_stock()
        {
            Product(basePrice: 1000, stock: 4);
            _carts.Setup(r => r.GetCartItemByIdAsync("i1")).ReturnsAsync(new cart_item_model { Id = "i1", CartId = "c1", ProductId = "p1", Quantity = 1 });

            Assert.Equal(400, (await Carts().UpdateCartItem("i1", new UpdateCartItemRequest { Quantity = 5 }, null).Read()).Status);
            Assert.Equal(200, (await Carts().UpdateCartItem("i1", new UpdateCartItemRequest { Quantity = 4 }, null).Read()).Status);
        }

        [Fact]
        public async Task Clear_cart_removes_its_items()
        {
            Assert.Equal(200, (await Carts().ClearCart(null, null).Read()).Status);
            _carts.Verify(r => r.ClearCartItemsAsync("c1"), Times.Once);
        }
    }
}
