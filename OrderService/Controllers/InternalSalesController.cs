using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrderService.Data;

namespace OrderService.Controllers
{
    public record SoldRecentlyRequest(int Days);

    [ApiController]
    [Route("api/internal/sold-recently")]
    public class InternalSalesController : ControllerBase
    {
        private readonly OrderDbContext _db;
        private readonly IConfiguration _config;
        public InternalSalesController(OrderDbContext db, IConfiguration config)
        {
            _db = db;
            _config = config;
        }

        // POST /api/internal/sold-recently { days } -> ids of products in PAID orders within the window
        [HttpPost]
        public async Task<IActionResult> Get(SoldRecentlyRequest req)
        {
            var key = _config["Internal:Key"] ?? "CHANGE_ME_INTERNAL_KEY";
            if (Request.Headers["X-Internal-Key"] != key) return Unauthorized();

            var since = DateTime.UtcNow.AddDays(-Math.Max(1, req.Days));
            var ids = await _db.Orders
                .Where(o => o.Status == "Paid" && o.CreatedAt >= since)
                .SelectMany(o => o.Items.Select(i => i.ProductId))
                .Distinct()
                .ToListAsync();

            return Ok(ids);
        }
    }
}