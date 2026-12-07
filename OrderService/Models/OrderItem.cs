namespace OrderService.Models
{
    public class OrderItem
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public int ProductId { get; set; }        // plain id, no link to a Products table
        public string ProductName { get; set; } = string.Empty;
        public decimal Price { get; set; }        // price at the time of purchase
        public int Quantity { get; set; }
    }
}