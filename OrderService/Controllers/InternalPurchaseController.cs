using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrderService.Data;

namespace OrderService.Controllers
{
    [ApiController]
    [Route("api/internal/purchase-check")]
    [Authorize]
    public class InternalPurchaseController : ControllerBase
    {
        private readonly OrderDbContext _db;
        public InternalPurchaseController(OrderDbContext db) => _db = db;

        // GET /api/internal/purchase-check/5  -> has the logged-in user bought product 5?
        [HttpGet("{productId:int}")]
        public async Task<IActionResult> Check(int productId)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            var hasPurchased = await _db.Orders.AnyAsync(o =>
                o.UserId == userId && o.Status == "Paid" &&
                o.Items.Any(i => i.ProductId == productId));

            return Ok(new { hasPurchased });
        }
    }
}