using EcommerceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Review> Reviews => Set<Review>();

        protected override void OnModelCreating(ModelBuilder b)
        {
            b.Entity<Review>(e =>
            {
                e.HasIndex(r => new { r.ProductId, r.UserId }).IsUnique();   // one review per user per product
                e.Property(r => r.UserName).HasMaxLength(200);
                e.Property(r => r.Comment).HasMaxLength(1000);
            });
        }
    }
}