using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderService.Data;
using Shop.Contracts;

namespace OrderService.BackgroundJobs
{
    // Every minute, republishes OrderPaid for paid orders whose event was never sent (RabbitMQ was down).
    public class PendingWorkService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        public PendingWorkService(IServiceScopeFactory scopes) => _scopes = scopes;

        protected override async Task ExecuteAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
                    var publish = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();

                    var pending = await db.Orders.Include(o => o.Items)
                        .Where(o => o.Status == "Paid" && (o.FulfilmentPending || o.CouponRedeemPending))
                        .Take(20).ToListAsync(ct);

                    foreach (var o in pending)
                    {
                        await publish.Publish(new OrderPaid(
                            o.Id,
                            o.UserId,
                            o.Items.Select(i => new OrderPaidItem(i.ProductId, i.Quantity)).ToList(),
                            o.CouponId,
                            o.DiscountAmount), ct);

                        o.FulfilmentPending = false;
                        o.CouponRedeemPending = false;
                        await db.SaveChangesAsync(ct);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Console.WriteLine("ORDER RETRY JOB ERROR: " + ex.Message);
                }

                await Task.Delay(TimeSpan.FromMinutes(1), ct);
            }
        }
    }
}