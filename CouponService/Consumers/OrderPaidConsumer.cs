using CouponService.Data;
using CouponService.Models;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Shop.Contracts;

namespace CouponService.Consumers
{
    public class OrderPaidConsumer : IConsumer<OrderPaid>
    {
        private readonly CouponDbContext _db;
        public OrderPaidConsumer(CouponDbContext db) => _db = db;

        public async Task Consume(ConsumeContext<OrderPaid> context)
        {
            var m = context.Message;
            if (m.CouponId == null) return;   // order had no coupon

            // safe to receive twice: an order is only ever redeemed once
            if (await _db.CouponRedemptions.AnyAsync(r => r.CouponId == m.CouponId && r.OrderId == m.OrderId))
                return;

            using var tx = await _db.Database.BeginTransactionAsync();
            await _db.Coupons.Where(c => c.Id == m.CouponId)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedCount, c => c.UsedCount + 1));

            _db.CouponRedemptions.Add(new CouponRedemption
            {
                CouponId = m.CouponId.Value,
                UserId = m.UserId,
                OrderId = m.OrderId,
                DiscountAmount = m.DiscountAmount
            });

            try { await _db.SaveChangesAsync(); }
            catch (DbUpdateException) { return; }   // already redeemed (unique index)
1
            await tx.CommitAsync();
        }
    }
}