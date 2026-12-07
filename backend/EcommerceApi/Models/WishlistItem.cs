namespace EcommerceApi.Models
{
    // One row = "this user wishlisted this product".
    // Maps to the "WishlistItems" table.
    public class WishlistItem
    {
        public int Id { get; set; }

        // Which customer owns this wishlist entry
        public int UserId { get; set; }
        public User? User { get; set; }

        // Which product they wishlisted
        public int ProductId { get; set; }
        public Product? Product { get; set; }

        public DateTime AddedAt { get; set; } = DateTime.UtcNow;
    }
}