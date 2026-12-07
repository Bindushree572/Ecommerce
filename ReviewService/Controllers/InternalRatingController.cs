using EcommerceApi.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Controllers
{
    public record RatingsRequest(List<int> ProductIds);

    // Used by the main API (service to service). Protected by the internal key, no user token needed.
    [ApiController]
    [Route("api/internal/ratings")]
    public class InternalRatingController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly IConfiguration _config;

        public InternalRatingController(AppDbContext db, IConfiguration config)
        {
            _db = db;
            _config = config;
        }

        [HttpPost]
        public async Task<IActionResult> Get(RatingsRequest req)
        {
            var key = _config["Internal:Key"] ?? "CHANGE_ME_INTERNAL_KEY";
            if (Request.Headers["X-Internal-Key"] != key) return Unauthorized();

            var ids = req.ProductIds.Distinct().Take(200).ToList();

            var rows = await _db.Reviews
                .Where(r => ids.Contains(r.ProductId) && !r.IsHidden && !r.IsDeleted)
                .GroupBy(r => r.ProductId)
                .Select(g => new
                {
                    ProductId = g.Key,
                    Count = g.Count(),
                    Average = g.Average(r => (double)r.Rating)
                })
                .ToListAsync();

            return Ok(rows.Select(r => new
            {
                productId = r.ProductId,
                count = r.Count,
                average = Math.Round(r.Average, 1)
            }));
        }
    }
}