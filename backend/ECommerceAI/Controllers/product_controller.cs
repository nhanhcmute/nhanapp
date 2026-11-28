using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using ECommerceAI.Models.Product;
using ECommerceAI.Models.Common;
using ECommerceAI.Repositories.Interfaces;

namespace ECommerceAI.Controllers
{
    [ApiController]
    [Route("product.ctr")]
    public class product_controller : ControllerBase
    {
        private readonly IProductRepo _productRepo;
        private readonly ILogger<product_controller> _logger;
        private readonly IMemoryCache _cache;

        public product_controller(IProductRepo productRepo, ILogger<product_controller> logger, IMemoryCache cache)
        {
            _productRepo = productRepo;
            _logger = logger;
            _cache = cache;
        }

        /// <summary>
        /// Lấy tất cả products
        /// POST /product.ctr/get_all
        /// </summary>
        [HttpPost("get_all")]
        public async Task<IActionResult> get_all()
        {
            try
            {
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                
                // Sử dụng memory cache để tăng tốc độ
                const string cacheKey = "products_all";
                if (!_cache.TryGetValue(cacheKey, out IEnumerable<product_model>? products))
                {
                    products = await _productRepo.GetAllAsync();
                    
                    // Cache trong 5 phút
                    var cacheOptions = new MemoryCacheEntryOptions
                    {
                        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
                        SlidingExpiration = TimeSpan.FromMinutes(2),
                        Priority = CacheItemPriority.Normal
                    };
                    
                    _cache.Set(cacheKey, products, cacheOptions);
                    _logger.LogInformation($"Products loaded from database and cached");
                }
                else
                {
                    _logger.LogInformation($"Products loaded from cache");
                }
                
                stopwatch.Stop();
                _logger.LogInformation($"GetAllAsync took {stopwatch.ElapsedMilliseconds}ms");
                
                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = products
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting all products");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi lấy danh sách sản phẩm",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Lấy product theo ID
        /// POST /product.ctr/get_by_id
        /// </summary>
        [HttpPost("get_by_id")]
        [ResponseCache(Duration = 60, VaryByQueryKeys = new[] { "*" })]
public async Task<IActionResult> get_by_id([FromBody] GetProductByIdRequest request)
{
    try
    {
        if (string.IsNullOrWhiteSpace(request.id))
        {
            return BadRequest(new
            {
                status = 400,
                message = "ID không được để trống",
                data = (object?)null
            });
        }

        // --- Xử lý linh hoạt cho cả ObjectId và string thường ---
        var product = await _productRepo.GetByIdAsync(request.id);

        if (product == null)
        {
            return NotFound(new
            {
                status = 404,
                message = $"Không tìm thấy sản phẩm với ID: {request.id}",
                data = (object?)null
            });
        }

        return Ok(new
        {
            status = 200,
            message = "Lấy sản phẩm thành công",
            data = product
        });
    }
    catch (FormatException ex)
    {
        _logger.LogError(ex, "ID không hợp lệ: {Id}", request.id);
        return BadRequest(new
        {
            status = 400,
            message = $"ID '{request.id}' không hợp lệ",
            data = (object?)null
        });
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Error getting product by id: {Id}", request.id);
        return StatusCode(500, new
        {
            status = 500,
            message = "Đã xảy ra lỗi khi lấy sản phẩm",
            data = (object?)null
        });
    }
}


        /// <summary>
        /// Tìm kiếm products
        /// POST /product.ctr/search
        /// </summary>
        [HttpPost("search")]
        public async Task<IActionResult> search([FromBody] string q)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(q))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Từ khóa tìm kiếm không được để trống",
                        data = (object?)null
                    });
                }

                var products = await _productRepo.SearchAsync(q);
                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = products
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching products");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi tìm kiếm sản phẩm",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Sắp xếp products
        /// POST /product.ctr/get_sorted
        /// </summary>
        [HttpPost("get_sorted")]
        public async Task<IActionResult> get_sorted([FromBody] string sort_by)
        {
            try
            {
                var products = await _productRepo.GetSortedAsync(sort_by);
                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = products
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error sorting products");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi sắp xếp sản phẩm",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Tạo product mới
        /// POST /product.ctr/create
        /// </summary>
        [Authorize(Roles = Roles.Admin)]
        [HttpPost("create")]
        public async Task<IActionResult> create([FromBody] product_model product)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(product.Name))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "Tên sản phẩm không được để trống",
                        data = (object?)null
                    });
                }

                // Auto update status based on quantity
                if (product.Quantity == 0)
                {
                    product.Status = "Hết hàng";
                }

                var createdProduct = await _productRepo.CreateAsync(product);
                
                // Invalidate cache khi có sản phẩm mới
                _cache.Remove("products_all");
                
                return Ok(new
                {
                    status = 200,
                    message = "Tạo sản phẩm thành công",
                    data = createdProduct
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating product");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi tạo sản phẩm",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Cập nhật product
        /// POST /product.ctr/update
        /// </summary>
        [Authorize(Roles = Roles.Admin)]
        [HttpPost("update")]
        public async Task<IActionResult> update([FromBody] product_model product)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(product.Id))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "ID không được để trống",
                        data = (object?)null
                    });
                }

                var existingProduct = await _productRepo.GetByIdAsync(product.Id);
                if (existingProduct == null)
                {
                    return NotFound(new
                    {
                        status = 404,
                        message = "Không tìm thấy sản phẩm",
                        data = (object?)null
                    });
                }
                
                // Auto update status based on quantity
                if (product.Quantity == 0)
                {
                    product.Status = "Hết hàng";
                }
                else if (product.Status == "Hết hàng" && product.Quantity > 0)
                {
                    product.Status = "Còn hàng";
                }

                var updatedProduct = await _productRepo.UpdateAsync(product.Id, product);
                
                // Invalidate cache khi có cập nhật
                _cache.Remove("products_all");
                
                return Ok(new
                {
                    status = 200,
                    message = "Cập nhật sản phẩm thành công",
                    data = updatedProduct
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating product: {Id}", product.Id);
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi cập nhật sản phẩm",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Xóa product
        /// POST /product.ctr/delete
        /// </summary>
        [Authorize(Roles = Roles.Admin)]
        [HttpPost("delete")]
        public async Task<IActionResult> delete([FromBody] string id)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(id))
                {
                    return BadRequest(new
                    {
                        status = 400,
                        message = "ID không được để trống",
                        data = (object?)null
                    });
                }

                var deleted = await _productRepo.DeleteAsync(id);
                if (!deleted)
                {
                    return NotFound(new
                    {
                        status = 404,
                        message = "Không tìm thấy sản phẩm",
                        data = (object?)null
                    });
                }

                // Invalidate cache khi có xóa
                _cache.Remove("products_all");

                return Ok(new
                {
                    status = 200,
                    message = "Xóa sản phẩm thành công",
                    data = new { success = true }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting product: {Id}", id);
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi xóa sản phẩm",
                    data = (object?)null
                });
            }
        }

        /// <summary>
        /// Lấy products với phân trang
        /// POST /product.ctr/get_paged
        /// </summary>
        [HttpPost("get_paged")]
        public async Task<IActionResult> get_paged([FromBody] PagingRequest request)
        {
            try
            {
                if (request.page < 1) request.page = 1;
                if (request.page_size < 1) request.page_size = 5;

                var result = await _productRepo.GetPagedAsync(request.page, request.page_size, request.pet_type, request.category);
                return Ok(new
                {
                    status = 200,
                    message = "Success",
                    data = result
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting paged products");
                return StatusCode(500, new
                {
                    status = 500,
                    message = "Đã xảy ra lỗi khi lấy danh sách sản phẩm",
                    data = (object?)null
                });
            }
        }
    }
}

