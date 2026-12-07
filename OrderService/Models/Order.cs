namespace OrderService.Models
{
    public class Order
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = "Pending";   // Pending, then Paid

        public string? RazorpayOrderId { get; set; }
        public string? RazorpayPaymentId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public decimal SubTotal { get; set; }
        public decimal DiscountAmount { get; set; }
        public string? CouponCode { get; set; }
        public int? CouponId { get; set; }

        // Follow-up work after payment. Each flag is retried until it succeeds.
        public bool CouponRedeemPending { get; set; }
        public bool FulfilmentPending { get; set; }   // reduce stock + clear cart in the main API

        // Cart rows that were checked out, so the cart can be cleared after payment
        public string? CartItemIdsCsv { get; set; }

        public string? ShippingName { get; set; }
        public string? ShippingPhone { get; set; }
        public string? ShippingLine1 { get; set; }
        public string? ShippingLine2 { get; set; }
        public string? ShippingCity { get; set; }
        public string? ShippingState { get; set; }
        public string? ShippingPincode { get; set; }

        public List<OrderItem> Items { get; set; } = new();
    }
}