using System.Globalization;
using EcommerceApi.Data;
using EcommerceApi.DTOs;
using EcommerceApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;
using System.Linq.Expressions;
using EcommerceApi.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.OutputCaching;
using EcommerceApi.Caching;
using EcommerceApi.Services;

namespace EcommerceApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]   // becomes /api/product
    [Authorize]                   // must be logged in for everything in this controller
    public class ProductController : ControllerBase
    {
        // One shared Product -> DTO mapping that EF Core turns into SQL (used by the related-products list)
        private static readonly Expression<Func<Product, ProductResponseDto>> ToDto = p => new ProductResponseDto
        {
            Id = p.Id,
            Name = p.Name,
            Description = p.Description,
            ImageUrl = p.ImageUrl,
            Category = p.Category,
            Price = p.Price,
            Quantity = p.Quantity
        };

        private readonly AppDbContext _db;
        private readonly ILogger<ProductController> _logger;

        private readonly IDistributedCache _cache;            // Redis
        private readonly IHubContext<NotificationHub> _hub;   // lets a controller push messages through SignalR
        private readonly IOutputCacheStore _outputCache;      // lets us evict cached product-list responses
        private readonly RatingClient _ratings;               // asks ReviewService for ratings

        private const string VersionKey = "catalog:version";  // changes on every product write (used by related-products keys)
        private static readonly DistributedCacheEntryOptions Ttl =
            new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(3) };

        public ProductController(AppDbContext db, ILogger<ProductController> logger,
            IDistributedCache cache, IHubContext<NotificationHub> hub, IOutputCacheStore outputCache,
            RatingClient ratings)
        {
            _db = db;
            _logger = logger;
            _cache = cache;
            _hub = hub;
            _outputCache = outputCache;
            _ratings = ratings;
        }

        // Clears everything that depends on product data:
        //  1) all cached product-list HTTP responses (output cache, tag "products")
        //  2) the categories list in Redis
        //  3) the single-product entry in Redis (when an id is given)
        //  4) all "related products" entries, by bumping the catalog version
        private async Task InvalidateCatalogAsync(int? id = null)
        {
            await _outputCache.EvictByTagAsync(ProductListCachePolicy.Tag, default);
            await _cache.RemoveAsync("categories");
            if (id.HasValue)
                await _cache.RemoveAsync($"product:{id.Value}");
            await _cache.SetStringAsync(VersionKey, Guid.NewGuid().ToString("N"));
        }

        // GET /api/product
        // All filters are optional and can be combined. Any logged-in user can view.
        // Only ACTIVE products are returned (products flagged by the background service are hidden).
        // Soft-deleted products are hidden automatically by the global filter in AppDbContext.
        // Ratings now come from ReviewService (shown as 0 if it is unreachable).
        // The whole response is output-cached (each different query string = its own cache entry).
        [HttpGet]
        [OutputCache(PolicyName = ProductListCachePolicy.Name)]
        public async Task<IActionResult> GetAll(
            [FromQuery] string? search,
            [FromQuery] decimal? minPrice,
            [FromQuery] decimal? maxPrice,
            [FromQuery] string? category,
            [FromQuery] bool? inStockOnly,
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 10)
        {
            // only active products are visible to users
            var query = _db.Products.Where(p => !p.IsInactive);

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(p => p.Name.Contains(search));

            if (minPrice.HasValue)
                query = query.Where(p => p.Price >= minPrice.Value);

            if (maxPrice.HasValue)
                query = query.Where(p => p.Price <= maxPrice.Value);

            if (!string.IsNullOrWhiteSpace(category))
                query = query.Where(p => p.Category == category);

            if (inStockOnly == true)
                query = query.Where(p => p.Quantity > 0);

            // Count ALL matching rows first, BEFORE Skip/Take are applied -
            // this is the "how many pages exist in total" number.
            var totalCount = await query.CountAsync();

            var products = await query
                .OrderByDescending(p => p.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(p => new ProductResponseDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Description = p.Description,
                    ImageUrl = p.ImageUrl,
                    Category = p.Category,
                    Price = p.Price,
                    Quantity = p.Quantity
                })
                .ToListAsync();

            // ratings come from ReviewService; if it is down, they stay 0 and the page still loads
            var ratings = await _ratings.GetAsync(products.Select(p => p.Id));
            if (ratings != null)
                foreach (var p in products)
                    if (ratings.TryGetValue(p.Id, out var r))
                    {
                        p.AverageRating = r.Average;
                        p.ReviewCount = r.Count;
                    }

            var result = new PagedResultDto<ProductResponseDto>
            {
                Items = products,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
            };

            return Ok(result);
        }


        // Categories of ACTIVE products only (cached in Redis)
        [HttpGet("categories")]
        public async Task<IActionResult> GetCategories()
        {
            var cached = await _cache.GetStringAsync("categories");
            if (cached != null)
            {
                return Ok(JsonSerializer.Deserialize<List<string>>(cached));
            }

            var categories = await _db.Products
                .Where(p => !p.IsInactive && p.Category != null && p.Category != "")
                .Select(p => p.Category)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            await _cache.SetStringAsync("categories", JsonSerializer.Serialize(categories), Ttl);

            return Ok(categories);
        }

        // GET /api/product/5   -> one ACTIVE product with its rating (cached in Redis). Inactive = 404.
        // The rating comes from ReviewService.
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var key = $"product:{id}";

            var cached = await _cache.GetStringAsync(key);
            if (cached != null)
                return Ok(JsonSerializer.Deserialize<ProductResponseDto>(cached));

            var product = await _db.Products
                .Where(p => p.Id == id && !p.IsInactive)
                .Select(p => new ProductResponseDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Description = p.Description,
                    ImageUrl = p.ImageUrl,
                    Category = p.Category,
                    Price = p.Price,
                    Quantity = p.Quantity
                })
                .FirstOrDefaultAsync();

            if (product == null)
                return NotFound(new { message = "Product not found." });   // misses are never cached

            var ratings = await _ratings.GetAsync(new[] { id });
            if (ratings != null)
            {
                if (ratings.TryGetValue(id, out var r))
                {
                    product.AverageRating = r.Average;
                    product.ReviewCount = r.Count;
                }
                // only cache when the ratings are real, so a ReviewService outage isn't cached as 0 stars
                await _cache.SetStringAsync(key, JsonSerializer.Serialize(product), Ttl);
            }
            return Ok(product);
        }

        // GET /api/product/5/related?count=6   -> same category, closest price first (cached in Redis)
        // Only ACTIVE products appear, and an inactive source product returns 404.
        [HttpGet("{id:int}/related")]
        public async Task<IActionResult> GetRelated(int id, [FromQuery] int count = 6)
        {
            count = Math.Clamp(count, 1, 12);

            // The version is part of the key, so bumping it makes every old related entry unreachable.
            var version = await _cache.GetStringAsync(VersionKey) ?? "0";
            var key = $"product:{id}:related:{count}:v{version}";

            var cached = await _cache.GetStringAsync(key);
            if (cached != null)
                return Ok(JsonSerializer.Deserialize<List<ProductResponseDto>>(cached));

            var source = await _db.Products
                .Where(p => p.Id == id && !p.IsInactive)
                .Select(p => new { p.Category, p.Price })
                .FirstOrDefaultAsync();

            if (source == null)
                return NotFound(new { message = "Product not found." });

            List<ProductResponseDto> related;

            if (string.IsNullOrWhiteSpace(source.Category))
            {
                related = new List<ProductResponseDto>();   // no category, so nothing to match on
            }
            else
            {
                related = await _db.Products
                    .Where(p => p.Id != id && p.Quantity > 0 && !p.IsInactive && p.Category == source.Category)
                    .OrderBy(p => Math.Abs(p.Price - source.Price))   // closest price first
                    .Take(count)
                    .Select(ToDto)
                    .ToListAsync();
            }

            await _cache.SetStringAsync(key, JsonSerializer.Serialize(related), Ttl);
            return Ok(related);
        }

        // GET /api/product/inactive
        // Lists the products hidden from users by the background service. Admin only.
        [HttpGet("inactive")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetInactive()
        {
            var items = await _db.Products
                .Where(p => p.IsInactive)
                .OrderBy(p => p.InactiveSince)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Category,
                    p.Price,
                    p.Quantity,
                    p.CreatedAt,
                    p.InactiveSince
                })
                .ToListAsync();

            return Ok(items);
        }

        // POST /api/product/add
        // Manual single-product add. Admin only.
        [HttpPost("add")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Add(ProductDto dto)
        {
            var product = new Product
            {
                Name = dto.Name,
                Description = dto.Description,
                ImageUrl = dto.ImageUrl,
                Category = dto.Category,
                Price = dto.Price,
                Quantity = dto.Quantity
            };

            _db.Products.Add(product);
            await _db.SaveChangesAsync();
            _logger.LogInformation("Product added: {Name}, Price: {Price}", product.Name, product.Price);
            await InvalidateCatalogAsync(product.Id);

            return Ok(new { message = "Product added successfully.", product.Id });
        }

        // DELETE /api/product/5
        // Soft delete a single product. Admin only.
        // The row stays in the database (IsDeleted = true) and disappears from the shop.
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            // FirstOrDefaultAsync (not FindAsync) so the "not deleted" filter always applies.
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product == null)
                return NotFound(new { message = "Product not found." });

            // Nobody should keep a hidden product in their cart or wishlist.
            // These two tables are temporary data, so they are really deleted.
            var cartRows = await _db.CartItems.Where(c => c.ProductId == id).ToListAsync();
            var wishRows = await _db.WishlistItems.Where(w => w.ProductId == id).ToListAsync();
            _db.CartItems.RemoveRange(cartRows);
            _db.WishlistItems.RemoveRange(wishRows);

            _db.Products.Remove(product);   // becomes a soft delete inside AppDbContext
            await _db.SaveChangesAsync();   // all the changes save together
            await InvalidateCatalogAsync(id);

            _logger.LogInformation("Product {Id} soft-deleted ({Carts} cart rows, {Wishes} wishlist rows cleared)",
                id, cartRows.Count, wishRows.Count);

            return Ok(new { message = "Product deleted." });
        }

        // DELETE /api/product/delete-all
        // Soft deletes every product - useful for cleaning up test/demo data.
        // Nothing is lost: rows stay in the database with IsDeleted = true. Admin only.
        [HttpDelete("delete-all")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteAll()
        {
            var all = await _db.Products.ToListAsync();
            var ids = all.Select(p => p.Id).ToList();

            _db.CartItems.RemoveRange(await _db.CartItems.Where(c => ids.Contains(c.ProductId)).ToListAsync());
            _db.WishlistItems.RemoveRange(await _db.WishlistItems.Where(w => ids.Contains(w.ProductId)).ToListAsync());

            _db.Products.RemoveRange(all);   // soft delete
            await _db.SaveChangesAsync();

            // Remove every single-product entry, then everything else.
            foreach (var p in all)
                await _cache.RemoveAsync($"product:{p.Id}");
            await InvalidateCatalogAsync();

            _logger.LogWarning("delete-all: {Count} product(s) soft-deleted", all.Count);
            return Ok(new { message = $"Deleted {all.Count} product(s)." });
        }

        // PUT /api/product/5
        // Edit an existing product. Admin only.
        [HttpPut("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Update(int id, ProductDto dto)
        {
            // FirstOrDefaultAsync (not FindAsync) so a soft-deleted product can't be edited.
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product == null)
                return NotFound(new { message = "Product not found." });

            // Remember the stock BEFORE overwriting it - this is how we detect "0 -> more than 0".
            var oldQuantity = product.Quantity;

            product.Name = dto.Name;
            product.Description = dto.Description;
            product.ImageUrl = dto.ImageUrl;
            product.Category = dto.Category;
            product.Price = dto.Price;
            product.Quantity = dto.Quantity;

            // Debug line (shows as a warning). Safe to remove.
            _logger.LogWarning("UPDATE CHECK: product {Id} stock {Old} -> {New}", id, oldQuantity, product.Quantity);
            await _db.SaveChangesAsync();
            _logger.LogInformation("Product {Id} updated: {Name}", id, product.Name);

            // Clear product lists, categories, this product's entry and related lists.
            await InvalidateCatalogAsync(id);

            // Back in stock: tell every customer who wishlisted this product.
            if (oldQuantity == 0 && product.Quantity > 0)
            {
                await NotifyBackInStockAsync(product);
            }

            return Ok(new { message = "Product updated successfully." });
        }

        // Finds the customers who wishlisted this product and pushes a SignalR message to each.
        // A notification failure must never fail the admin's update (the stock change is already saved),
        // so errors are logged and swallowed.
        private async Task NotifyBackInStockAsync(Product product)
        {
            try
            {
                var userIds = await _db.WishlistItems
                    .Where(w => w.ProductId == product.Id)
                    .Select(w => w.UserId.ToString())
                    .ToListAsync();

                if (userIds.Count == 0)
                {
                    _logger.LogInformation("Product {Id} back in stock, but nobody has it wishlisted", product.Id);
                    return;
                }

                // Send to each wishlisting customer's group.
                // The hub adds every connection to a group called "user-<id>" when it connects.
                var groups = userIds.Select(NotificationHub.GroupFor).ToList();

                await _hub.Clients.Groups(groups).SendAsync("ProductBackInStock", new
                {
                    productId = product.Id,
                    productName = product.Name,
                    message = $"Good news! {product.Name} is back in stock."
                });

                _logger.LogInformation("Back-in-stock notification for product {Id} sent to group(s): {Groups}",
                    product.Id, string.Join(", ", groups));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send back-in-stock notification for product {Id}", product.Id);
            }
        }

        // POST /api/product/upload-csv
        // Bulk add via CSV file. Admin only.
        // Expected CSV format (with header row):
        // Name,Price,Quantity,Description,ImageUrl,Category
        // Keyboard,999.00,50,Mechanical keyboard,https://example.com/keyboard.jpg,Electronics
        // (Description, ImageUrl, and Category are all optional columns.)
        [HttpPost("upload-csv")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UploadCsv(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "No file uploaded." });

            if (!file.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { message = "Please upload a .csv file." });

            var addedProducts = new List<Product>();
            var errors = new List<string>();

            using (var reader = new StreamReader(file.OpenReadStream()))
            {
                string? line;
                int lineNumber = 0;
                bool isFirstLine = true;

                while ((line = await reader.ReadLineAsync()) != null)
                {
                    lineNumber++;

                    // Skip the header row
                    if (isFirstLine)
                    {
                        isFirstLine = false;
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(line))
                        continue; // skip blank lines

                    var columns = line.Split(',');

                    if (columns.Length < 3)
                    {
                        errors.Add($"Line {lineNumber}: expected at least 3 columns (Name,Price,Quantity), got {columns.Length}");
                        continue;
                    }

                    var name = columns[0].Trim();
                    var priceText = columns[1].Trim();
                    var quantityText = columns[2].Trim();
                    var description = columns.Length > 3 ? columns[3].Trim() : string.Empty;
                    var imageUrl = columns.Length > 4 ? columns[4].Trim() : string.Empty;
                    var category = columns.Length > 5 ? columns[5].Trim() : string.Empty;

                    if (string.IsNullOrWhiteSpace(name))
                    {
                        errors.Add($"Line {lineNumber}: product name is empty");
                        continue;
                    }

                    if (!decimal.TryParse(priceText, NumberStyles.Any, CultureInfo.InvariantCulture, out var price))
                    {
                        errors.Add($"Line {lineNumber}: '{priceText}' is not a valid price");
                        continue;
                    }

                    if (!int.TryParse(quantityText, out var quantity))
                    {
                        errors.Add($"Line {lineNumber}: '{quantityText}' is not a valid quantity");
                        continue;
                    }

                    addedProducts.Add(new Product
                    {
                        Name = name,
                        Price = price,
                        Quantity = quantity,
                        Description = description,
                        ImageUrl = imageUrl,
                        Category = category
                    });
                }
            }

            if (addedProducts.Count > 0)
            {
                _db.Products.AddRange(addedProducts);
                await _db.SaveChangesAsync();
                await InvalidateCatalogAsync();
            }
            _logger.LogInformation("CSV upload: {AddedCount} added, {ErrorCount} errors", addedProducts.Count, errors.Count);
            return Ok(new
            {
                message = $"{addedProducts.Count} product(s) added.",
                addedCount = addedProducts.Count,
                errorCount = errors.Count,
                errors
            });
        }
    }
}