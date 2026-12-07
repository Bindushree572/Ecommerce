namespace EcommerceApi.Models
{
    // One row per order whose stock/cart update has already been done.
    public class ProcessedOrder
    {
        public int OrderId { get; set; }
        public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
    }
}