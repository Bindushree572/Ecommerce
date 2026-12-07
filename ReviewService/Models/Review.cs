namespace EcommerceApi.Models
{
    public class Review
    {
        public int Id { get; set; }
        public int ProductId { get; set; }      // plain id, no link to a Products table
        public int UserId { get; set; }         // plain id, no link to a Users table
        public string UserName { get; set; } = string.Empty;   // copied when the review is written
        public int Rating { get; set; }
        public string Comment { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
        public bool IsHidden { get; set; }
        public bool IsDeleted { get; set; }
    }
}