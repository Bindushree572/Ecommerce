using System.Security.Claims;
using EcommerceApi.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Controllers
{
    public record SnapshotRequest(List<int>? CartItemIds, int AddressId);

    // Used by OrderService only (service to service).
    [ApiController]
    [Route("api/internal/order")]
    public class InternalOrderController : ControllerBase
    {
        private readonly AppDbContext _db;
        public InternalOrderController(AppDbContext db) => _db = db;

        // POST /api/internal/order/snapshot  (called with the user's token)
        [HttpPost("snapshot")]
        [Authorize]
        public async Task<IActionResult> Snapshot(SnapshotRequest req)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            var q = _db.CartItems.Where(c => c.UserId == userId);
            if (req.CartItemIds != null && req.CartItemIds.Count > 0)
                q = q.Where(c => req.CartItemIds.Contains(c.Id));

            var items = await q.Include(c => c.Product)
                .Select(c => new
                {
                    cartItemId = c.Id,
                    productId = c.ProductId,
                    name = c.Product!.Name,
                    price = c.Product.Price,
                    quantity = c.Quantity,
                    stock = c.Product.Quantity
                }).ToListAsync();

            var address = await _db.Addresses
                .Where(a => a.Id == req.AddressId && a.UserId == userId)
                .Select(a => new
                {
                    a.FullName, a.Phone, a.Line1, a.Line2, a.City, a.State, a.Pincode
                }).FirstOrDefaultAsync();

            return Ok(new { items, address });
        }
    }
}