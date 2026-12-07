using System.Security.Claims;
using EcommerceApi.Data;
using EcommerceApi.DTOs;
using EcommerceApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]   // becomes /api/wishlist
    [Authorize]                   // must be logged in; every query below is scoped to the caller's own user ID
    public class WishlistController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly ILogger<WishlistController> _logger;

        public WishlistController(AppDbContext db, ILogger<WishlistController> logger)
        {
            _db = db;
            _logger = logger;
        }

        // Same pattern as CartController: user ID comes from the JWT, never from the request body.
        private int GetCurrentUserId()
        {
            var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.Parse(idClaim!);
        }

        // GET /api/wishlist - the logged-in user's wishlist, newest first
        [HttpGet]
        public async Task<IActionResult> GetWishlist()
        {
            var userId = GetCurrentUserId();

            var items = await _db.WishlistItems
                .Where(w => w.UserId == userId)
                .OrderByDescending(w => w.AddedAt)
                .Select(w => new WishlistItemResponseDto
                {
                    ProductId = w.ProductId,
                    Name = w.Product!.Name,
                    ImageUrl = w.Product.ImageUrl,
                    Category = w.Product.Category,
                    Price = w.Product.Price,
                    Quantity = w.Product.Quantity,
                    AddedAt = w.AddedAt
                })
                .ToListAsync();

            return Ok(items);
        }

        // POST /api/wishlist  { "productId": 5 }
        [HttpPost]
        public async Task<IActionResult> Add(AddToWishlistDto dto)
        {
            var userId = GetCurrentUserId();

            var productExists = await _db.Products.AnyAsync(p => p.Id == dto.ProductId);
            if (!productExists)
                return NotFound(new { message = "Product not found." });

            var alreadyThere = await _db.WishlistItems
                .AnyAsync(w => w.UserId == userId && w.ProductId == dto.ProductId);
            if (alreadyThere)
                return Ok(new { message = "Already in your wishlist." });   // idempotent, not an error

            _db.WishlistItems.Add(new WishlistItem
            {
                UserId = userId,
                ProductId = dto.ProductId
            });

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Two quick clicks can race past the check above; the unique index catches the second one.
                return Ok(new { message = "Already in your wishlist." });
            }

            _logger.LogInformation("User {UserId} wishlisted product {ProductId}", userId, dto.ProductId);
            return Ok(new { message = "Added to wishlist." });
        }

        // DELETE /api/wishlist/5 - remove product 5 from MY wishlist
        [HttpDelete("{productId:int}")]
        public async Task<IActionResult> Remove(int productId)
        {
            var userId = GetCurrentUserId();

            var item = await _db.WishlistItems
                .FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == productId);
            if (item == null)
                return NotFound(new { message = "Not in your wishlist." });

            _db.WishlistItems.Remove(item);
            await _db.SaveChangesAsync();

            _logger.LogInformation("User {UserId} removed product {ProductId} from wishlist", userId, productId);
            return Ok(new { message = "Removed from wishlist." });
        }
    }
}