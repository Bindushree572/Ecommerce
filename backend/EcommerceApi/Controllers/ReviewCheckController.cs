using System.Security.Claims;
using EcommerceApi.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Controllers
{
    // Used by ReviewService (service to service). Answers: does the product exist, and what is the user's name.
    // The purchase check now lives in OrderService.
    [ApiController]
    [Route("api/internal/review-check")]
    [Authorize]
    public class ReviewCheckController : ControllerBase
    {
        private readonly AppDbContext _db;
        public ReviewCheckController(AppDbContext db) => _db = db;

        [HttpGet("{productId:int}")]
        public async Task<IActionResult> Check(int productId)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            var productExists = await _db.Products.AnyAsync(p => p.Id == productId);

            var userName = await _db.Users.Where(u => u.Id == userId)
                .Select(u => u.FullName).FirstOrDefaultAsync() ?? "Customer";

            return Ok(new { productExists, hasPurchased = false, userName });
        }
    }
}