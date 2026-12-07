using System.Security.Claims;
using EcommerceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommerceApi.Data
{
    public class AppDbContext : DbContext
    {
        private readonly IHttpContextAccessor? _http;

        // _http is only used to record WHO deleted a product. It is optional so that
        // EF tools (migrations) and code that runs without a web request still work.
        public AppDbContext(
            DbContextOptions<AppDbContext> options,
            IHttpContextAccessor? httpContextAccessor = null)
            : base(options)
        {
            _http = httpContextAccessor;
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<CartItem> CartItems { get; set; }
        public DbSet<LogEntry> LogEntries { get; set; }

        public DbSet<WishlistItem> WishlistItems { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<ProcessedOrder> ProcessedOrders { get; set; }
        public DbSet<Address> Addresses => Set<Address>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // User email must be unique.
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            // Cart item relationship.
            modelBuilder.Entity<CartItem>()
                .HasOne(c => c.Product)
                .WithMany()
                .HasForeignKey(c => c.ProductId);

            

            // Wishlist configuration.
            modelBuilder.Entity<WishlistItem>(e =>
            {
                e.HasIndex(w => new { w.UserId, w.ProductId }).IsUnique();

                e.HasOne(w => w.Product)
                    .WithMany()
                    .HasForeignKey(w => w.ProductId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(w => w.User)
                    .WithMany()
                    .HasForeignKey(w => w.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            
              // Refresh token configuration.
                modelBuilder.Entity<RefreshToken>(e =>
                {
                    // the token is looked up by its hash on every refresh
                    e.HasIndex(t => t.TokenHash).IsUnique();

                    e.HasOne(t => t.User)
                        .WithMany()
                        .HasForeignKey(t => t.UserId)
                        .OnDelete(DeleteBehavior.Cascade);
                });

                        modelBuilder.Entity<ProcessedOrder>(e =>
            {
                e.HasKey(p => p.OrderId);
                e.Property(p => p.OrderId).ValueGeneratedNever();   // the id comes from OrderService
            });



            // SOFT DELETE: PRODUCTS ONLY

            modelBuilder.Entity<Product>()
                .HasQueryFilter(p => !p.IsDeleted);

            

            // Hide cart and wishlist rows of deleted products.
            modelBuilder.Entity<CartItem>()
                .HasQueryFilter(c => !c.Product!.IsDeleted);

            modelBuilder.Entity<WishlistItem>()
                .HasQueryFilter(w => !w.Product!.IsDeleted);
        }

        // SOFT DELETE: PRODUCTS ONLY
        // Turns every Remove() of an ISoftDelete row (only Product) into an UPDATE.

        private void ApplySoftDelete()
        {
            // Who is deleting? The logged-in admin's email, or "system" outside a web request.
            var user = _http?.HttpContext?.User;
            var who = user?.FindFirstValue(ClaimTypes.Email)
                      ?? user?.Identity?.Name
                      ?? "system";

            foreach (var entry in ChangeTracker.Entries<ISoftDelete>()
                         .Where(e => e.State == EntityState.Deleted))
            {
                entry.State = EntityState.Modified;

                entry.Entity.IsDeleted = true;
                entry.Entity.DeletedAt = DateTime.UtcNow;
                entry.Entity.DeletedBy = who;
            }
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            ApplySoftDelete();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            ApplySoftDelete();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
    }
}