using EcommerceApi.Caching;
using EcommerceApi.Data;
using EcommerceApi.Models;
using MassTransit;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Shop.Contracts;

namespace EcommerceApi.Consumers
{
    public class OrderPaidConsumer : IConsumer<OrderPaid>
    {
        private readonly AppDbContext _db;
        private readonly IOutputCacheStore _outputCache;
        private readonly IDistributedCache _cache;
        private readonly ILogger<OrderPaidConsumer> _logger;

        public OrderPaidConsumer(AppDbContext db, IOutputCacheStore outputCache,
            IDistributedCache cache, ILogger<OrderPaidConsumer> logger)
        {
            _db = db;
            _outputCache = outputCache;
            _cache = cache;
            _logger = logger;
        }

        public async Task Consume(ConsumeContext<OrderPaid> context)
        {
            var m = context.Message;

            // already handled (message delivered twice, or the HTTP fulfil ran first)
            if (await _db.ProcessedOrders.AnyAsync(p => p.OrderId == m.OrderId))
                return;

            using var tx = await _db.Database.BeginTransactionAsync();

            foreach (var item in m.Items)
            {
                var pid = item.ProductId;
                var qty = item.Quantity;
                await _db.Products
                    .Where(p => p.Id == pid && p.Quantity >= qty)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.Quantity, p => p.Quantity - qty));
            }

            var pids = m.Items.Select(i => i.ProductId).ToList();
            var rows = await _db.CartItems
                .Where(c => c.UserId == m.UserId && pids.Contains(c.ProductId))
                .ToListAsync();
            _db.CartItems.RemoveRange(rows);

            _db.ProcessedOrders.Add(new ProcessedOrder { OrderId = m.OrderId });
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return;   // the HTTP fulfil processed this order at the same moment
            }
            await tx.CommitAsync();

            // Stock changed, so clear the caches that could still show the old number.
            try
            {
                await _outputCache.EvictByTagAsync(ProductListCachePolicy.Tag, default);
                foreach (var id in pids)
                    await _cache.RemoveAsync($"product:{id}");
                await _cache.SetStringAsync("catalog:version", Guid.NewGuid().ToString("N"));
            }
            catch (Exception ex)
            {
                // a cache problem must never fail the order; entries expire on their own
                _logger.LogError(ex, "Could not clear product caches after order {OrderId}", m.OrderId);
            }
        }
    }
}
