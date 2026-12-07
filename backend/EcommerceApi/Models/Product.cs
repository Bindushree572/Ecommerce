namespace EcommerceApi.Models
{
    public class Product : ISoftDelete
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public string ImageUrl { get; set; } = string.Empty;

        public string Category { get; set; } = string.Empty;

        public decimal Price { get; set; }

        public int Quantity { get; set; }

        

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Set by the background service when a product has had no recent sales.
        public bool IsInactive { get; set; }

        public DateTime? InactiveSince { get; set; }

        // --- Soft delete ---
        public bool IsDeleted { get; set; } = false;

        public DateTime? DeletedAt { get; set; }

        public string? DeletedBy { get; set; }
    }
}