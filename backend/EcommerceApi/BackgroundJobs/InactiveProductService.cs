using EcommerceApi.Caching;
using EcommerceApi.Data;
using EcommerceApi.Services;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace EcommerceApi.BackgroundJobs
{
    // Runs once at startup, then repeats every CheckIntervalMinutes.
    // Inactive = product older than N days AND no paid order containing it in the last N days.
    // Sales data now comes from OrderService. If it is unreachable, the run is skipped (nothing is changed).
    public class InactiveProductService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IConfiguration _config;
        private readonly ILogger<InactiveProductService> _logger;

        public InactiveProductService(IServiceScopeFactory scopeFactory, IConfiguration config,
            ILogger<InactiveProductService> logger)
        {
            _scopeFactory = scopeFactory;
            _config = config;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var days = _config.GetValue("InactiveProducts:DaysWithoutSales", 30);
            var interval = TimeSpan.FromMinutes(_config.GetValue("InactiveProducts:CheckIntervalMinutes", 1440));

            try
            {
                await RunOnceAsync(days, stoppingToken);

                using var timer = new PeriodicTimer(interval);
                while (await timer.WaitForNextTickAsync(stoppingToken))
                    await RunOnceAsync(days, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // the app is shutting down, nothing to do
            }
        }

        private async Task RunOnceAsync(int days, CancellationToken ct)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var sales = scope.ServiceProvider.GetRequiredService<SalesClient>();

                var now = DateTime.UtcNow;
                var cutoff = now.AddDays(-days);

                // ids of products sold in a PAID order inside the window, from OrderService
                var soldRecently = await sales.GetSoldRecentlyAsync(days, ct);
                if (soldRecently == null)
                {
                    // Without sales data we could wrongly hide products, so change nothing this run.
                    _logger.LogWarning("Inactive product check skipped: OrderService is unreachable");
                    return;
                }

                // FLAG: not flagged yet, older than the window, and not sold recently
                var toFlagIds = await db.Products
                    .Where(p => !p.IsInactive && p.CreatedAt < cutoff && !soldRecently.Contains(p.Id))
                    .Select(p => p.Id)
                    .ToListAsync(ct);

                var flagged = 0;
                if (toFlagIds.Count > 0)
                {
                    flagged = await db.Products
                        .Where(p => toFlagIds.Contains(p.Id))
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(p => p.IsInactive, true)
                            .SetProperty(p => p.InactiveSince, (DateTime?)now), ct);
                }

                // UN-FLAG: was flagged, but has sold again
                var toReactivateIds = await db.Products
                    .Where(p => p.IsInactive && soldRecently.Contains(p.Id))
                    .Select(p => p.Id)
                    .ToListAsync(ct);

                var reactivated = 0;
                if (toReactivateIds.Count > 0)
                {
                    reactivated = await db.Products
                        .Where(p => toReactivateIds.Contains(p.Id))
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(p => p.IsInactive, false)
                            .SetProperty(p => p.InactiveSince, (DateTime?)null), ct);
                }

                var totalInactive = await db.Products.CountAsync(p => p.IsInactive, ct);

                _logger.LogInformation(
                    "Inactive product check: {Flagged} newly flagged, {Reactivated} reactivated, {Total} inactive in total (no sales in {Days} days)",
                    flagged, reactivated, totalInactive, days);

                if (flagged > 0 || reactivated > 0)
                    await ClearCachesAsync(scope.ServiceProvider, toFlagIds.Concat(toReactivateIds), ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Inactive product check failed");
            }
        }

        private async Task ClearCachesAsync(IServiceProvider services, IEnumerable<int> changedIds, CancellationToken ct)
        {
            try
            {
                var outputCache = services.GetRequiredService<IOutputCacheStore>();
                var cache = services.GetRequiredService<IDistributedCache>();

                await outputCache.EvictByTagAsync(ProductListCachePolicy.Tag, ct);

                await cache.RemoveAsync("categories", ct);
                foreach (var id in changedIds)
                    await cache.RemoveAsync($"product:{id}", ct);
                await cache.SetStringAsync("catalog:version", Guid.NewGuid().ToString("N"), ct);

                _logger.LogInformation("Inactive product check: product caches cleared");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Inactive product check: could not clear caches");
            }
        }
    }
}