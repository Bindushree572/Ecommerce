using System.Security.Claims;
using EcommerceApi.Data;
using EcommerceApi.DTOs;
using EcommerceApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReviewService.Services;

namespace EcommerceApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ReviewController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly MainApiClient _main;

        public ReviewController(AppDbContext db, MainApiClient main)
        {
            _db = db;
            _main = main;
        }

        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // GET /api/review/product/5?pageNumber=1&pageSize=5
        [HttpGet("product/{productId:int}")]
        public async Task<IActionResult> GetForProduct(int productId,
            [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 5)
        {
            pageNumber = Math.Max(1, pageNumber);
            pageSize = Math.Clamp(pageSize, 1, 20);
            var userId = CurrentUserId;

            var query = _db.Reviews.Where(r => r.ProductId == productId && !r.IsHidden && !r.IsDeleted);

            var counts = await query.GroupBy(r => r.Rating)
                .Select(g => new { Rating = g.Key, Count = g.Count() })
                .ToListAsync();

            var breakdown = new int[5];
            foreach (var c in counts) breakdown[c.Rating - 1] = c.Count;
            var total = breakdown.Sum();
            var average = total == 0 ? 0 : Math.Round(counts.Sum(c => c.Rating * c.Count) / (double)total, 1);

            var items = await query
                .OrderByDescending(r => r.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new ReviewResponseDto
                {
                    Id = r.Id,
                    Rating = r.Rating,
                    Comment = r.Comment,
                    UserName = r.UserName,
                    CreatedAt = r.CreatedAt,
                    IsMine = r.UserId == userId
                })
                .ToListAsync();

            var mine = await query.Where(r => r.UserId == userId)
                .Select(r => new ReviewResponseDto
                {
                    Id = r.Id,
                    Rating = r.Rating,
                    Comment = r.Comment,
                    UserName = r.UserName,
                    CreatedAt = r.CreatedAt,
                    IsMine = true
                })
                .FirstOrDefaultAsync();

            // Reviews still show if the main API is down; only the "write a review" button is hidden.
            var canReview = false;
            if (mine == null)
            {
                var check = await _main.CheckAsync(productId);
                canReview = check?.HasPurchased == true;
            }

            return Ok(new ProductReviewsDto
            {
                Summary = new ReviewSummaryDto { Average = average, Count = total, Breakdown = breakdown },
                Reviews = new PagedResultDto<ReviewResponseDto>
                {
                    Items = items,
                    TotalCount = total,
                    PageNumber = pageNumber,
                    PageSize = pageSize,
                    TotalPages = (int)Math.Ceiling(total / (double)pageSize)
                },
                CanReview = canReview,
                MyReview = mine
            });
        }

        // POST /api/review
        [HttpPost]
        public async Task<IActionResult> Create(CreateReviewDto dto)
        {
            var userId = CurrentUserId;

            var check = await _main.CheckAsync(dto.ProductId);
            if (check == null)
                return StatusCode(503, new { message = "Could not verify your purchase right now. Please try again." });
            if (!check.ProductExists)
                return NotFound(new { message = "Product not found." });
            if (!check.HasPurchased)
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "You can only review products you have purchased." });

            if (await _db.Reviews.AnyAsync(r => r.ProductId == dto.ProductId && r.UserId == userId))
                return Conflict(new { message = "You have already reviewed this product." });

            var review = new Review
            {
                ProductId = dto.ProductId,
                UserId = userId,
                UserName = check.UserName,
                Rating = dto.Rating,
                Comment = dto.Comment.Trim()
            };
            _db.Reviews.Add(review);

            try { await _db.SaveChangesAsync(); }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "You have already reviewed this product." });
            }

            return Ok(new { message = "Review added.", id = review.Id });
        }

        // PUT /api/review/5
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, UpdateReviewDto dto)
        {
            var review = await _db.Reviews.FirstOrDefaultAsync(r => r.Id == id);
            if (review == null) return NotFound(new { message = "Review not found." });
            if (review.UserId != CurrentUserId)
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "You can only edit your own review." });

            review.Rating = dto.Rating;
            review.Comment = dto.Comment.Trim();
            review.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return Ok(new { message = "Review updated." });
        }

        // DELETE /api/review/5   (the owner, or an Admin moderating)
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var review = await _db.Reviews.FirstOrDefaultAsync(r => r.Id == id);
            if (review == null) return NotFound(new { message = "Review not found." });
            if (review.UserId != CurrentUserId && !User.IsInRole("Admin"))
                return StatusCode(StatusCodes.Status403Forbidden, new { message = "Not allowed." });

            _db.Reviews.Remove(review);
            await _db.SaveChangesAsync();
            return Ok(new { message = "Review deleted." });
        }
    }
}