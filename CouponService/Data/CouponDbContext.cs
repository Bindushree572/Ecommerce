using CouponService.Models;
using Microsoft.EntityFrameworkCore;

namespace CouponService.Data
{
    public class CouponDbContext : DbContext
    {
        public CouponDbContext(DbContextOptions<CouponDbContext> options) : base(options) { }

        public DbSet<Coupon> Coupons => Set<Coupon>();
        public DbSet<CouponRedemption> CouponRedemptions => Set<CouponRedemption>();

        protected override void OnModelCreating(ModelBuilder b)
        {
            b.Entity<Coupon>(e =>
            {
                e.HasIndex(c => c.Code).IsUnique();
                e.Property(c => c.Code).HasMaxLength(30);
                e.Property(c => c.Value).HasPrecision(18, 2);
                e.Property(c => c.MaxDiscount).HasPrecision(18, 2);
                e.Property(c => c.MinOrderAmount).HasPrecision(18, 2);
            });

            b.Entity<CouponRedemption>(e =>
            {
                // one user can redeem a given coupon only once
                e.HasIndex(r => new { r.CouponId, r.UserId }).IsUnique();
                e.Property(r => r.DiscountAmount).HasPrecision(18, 2);
            });
        }
    }
}
