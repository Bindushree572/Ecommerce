using Microsoft.EntityFrameworkCore;
using OrderService.Models;

namespace OrderService.Data
{
    public class OrderDbContext : DbContext
    {
        public OrderDbContext(DbContextOptions<OrderDbContext> options) : base(options) { }

        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();

        protected override void OnModelCreating(ModelBuilder b)
        {
            b.Entity<Order>(e =>
            {
                e.HasIndex(o => o.RazorpayOrderId);
                e.Property(o => o.TotalAmount).HasPrecision(18, 2);
                e.Property(o => o.SubTotal).HasPrecision(18, 2);
                e.Property(o => o.DiscountAmount).HasPrecision(18, 2);
                e.HasMany(o => o.Items).WithOne().HasForeignKey(i => i.OrderId);
            });

            b.Entity<OrderItem>(e =>
            {
                e.Property(i => i.Price).HasPrecision(18, 2);
            });
        }
    }
}