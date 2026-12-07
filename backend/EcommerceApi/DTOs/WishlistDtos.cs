namespace EcommerceApi.DTOs
{
    // What the frontend sends to add a product to the wishlist.
    public class AddToWishlistDto
    {
        public int ProductId { get; set; }
    }

    // What we send back when listing the wishlist: wishlist row + product info,
    // so the frontend needs no second request to show name/price/stock.
    public class WishlistItemResponseDto
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string ImageUrl { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Quantity { get; set; }
        public DateTime AddedAt { get; set; }
    }
}