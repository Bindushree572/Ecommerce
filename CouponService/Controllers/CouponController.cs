using System.Security.Claims;
using CouponService.Data;
using CouponService.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CouponService.Controllers
{
    public record ValidateRequest(string? Code, decimal SubTotal);
    public record RedeemRequest(int CouponId, int OrderId, decimal DiscountAmount);

    [ApiController]
    [Route("api/coupon")]
    [Authorize]
    public class CouponController : ControllerBase
    {
        private readonly CouponDbContext _db;
        public CouponController(CouponDbContext db) => _db = db;

        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // POST /api/coupon/validate  { code, subTotal }  -> preview only, nothing is consumed
        [HttpPost("validate")]
        public async Task<IActionResult> Validate(ValidateRequest req)
        {
            var userId = CurrentUserId;
            var subTotal = req.SubTotal;

            IActionResult Fail(string msg) => Ok(new
            {
                valid = false, message = msg, code = (string?)null, couponId = (int?)null,
                subTotal, discount = 0m, total = subTotal
            });

            if (string.IsNullOrWhiteSpace(req.Code)) return Fail("Enter a coupon code.");

            var code = req.Code.Trim().ToUpperInvariant();
            var coupon = await _db.Coupons.FirstOrDefaultAsync(c => c.Code == code);
            var now = DateTime.UtcNow;

            if (coupon == null || !coupon.IsActive) return Fail("Invalid coupon code.");
            if (coupon.StartsAt.HasValue && now < coupon.StartsAt.Value) return Fail("This coupon is not active yet.");
            if (coupon.ExpiresAt.HasValue && now > coupon.ExpiresAt.Value) return Fail("This coupon has expired.");
            if (subTotal < coupon.MinOrderAmount) return Fail($"Minimum order amount is \u20B9{coupon.MinOrderAmount:0.##}.");
            if (coupon.UsageLimit.HasValue && coupon.UsedCount >= coupon.UsageLimit.Value) return Fail("This coupon has been fully used.");
            if (await _db.CouponRedemptions.AnyAsync(r => r.CouponId == coupon.Id && r.UserId == userId))
                return Fail("You have already used this coupon.");

            var discount = coupon.DiscountType == "Percentage"
                ? Math.Round(subTotal * coupon.Value / 100m, 2, MidpointRounding.AwayFromZero)
                : coupon.Value;
            if (coupon.MaxDiscount.HasValue) discount = Math.Min(discount, coupon.MaxDiscount.Value);
            discount = Math.Min(discount, subTotal - 1m);   // keep at least 1 rupee payable for Razorpay
            if (discount < 0) discount = 0;

            return Ok(new
            {
                valid = true, message = $"Coupon {coupon.Code} applied.", code = coupon.Code,
                couponId = (int?)coupon.Id, subTotal, discount, total = subTotal - discount
            });
        }

        // POST /api/coupon/redeem  { couponId, orderId, discountAmount }  -> called after payment
        [HttpPost("redeem")]
        public async Task<IActionResult> Redeem(RedeemRequest req)
        {
            var userId = CurrentUserId;

            // calling it twice for the same order is safe: nothing is counted twice
            if (await _db.CouponRedemptions.AnyAsync(r => r.CouponId == req.CouponId && r.OrderId == req.OrderId))
                return Ok(new { message = "Already redeemed." });

            using var tx = await _db.Database.BeginTransactionAsync();
            var updated = await _db.Coupons
                .Where(c => c.Id == req.CouponId && (c.UsageLimit == null || c.UsedCount < c.UsageLimit))
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedCount, c => c.UsedCount + 1));
            if (updated == 0) return BadRequest(new { message = "This coupon has been fully used." });

            _db.CouponRedemptions.Add(new CouponRedemption
            {
                CouponId = req.CouponId,
                UserId = userId,
                OrderId = req.OrderId,
                DiscountAmount = req.DiscountAmount
            });

            try { await _db.SaveChangesAsync(); }
            catch (DbUpdateException) { return BadRequest(new { message = "You have already used this coupon." }); }

            await tx.CommitAsync();
            return Ok(new { message = "Coupon redeemed." });
        }
    }
}
