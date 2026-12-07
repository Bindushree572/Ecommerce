namespace Shop.Contracts
{
    public record OrderPaidItem(int ProductId, int Quantity);

    public record OrderPaid(
        int OrderId,
        int UserId,
        List<OrderPaidItem> Items,
        int? CouponId,
        decimal DiscountAmount);
}