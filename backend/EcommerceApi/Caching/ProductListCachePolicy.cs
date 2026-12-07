using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Primitives;

namespace EcommerceApi.Caching
{
    public sealed class ProductListCachePolicy : IOutputCachePolicy
    {
        public const string Name = "ProductList";
        public const string Tag = "products";

        public ValueTask CacheRequestAsync(OutputCacheContext context, CancellationToken ct)
        {
            var isRead = HttpMethods.IsGet(context.HttpContext.Request.Method)
                      || HttpMethods.IsHead(context.HttpContext.Request.Method);

            context.EnableOutputCaching = true;
            context.AllowCacheLookup = isRead;
            context.AllowCacheStorage = isRead;
            context.AllowLocking = true;
            context.ResponseExpirationTimeSpan = TimeSpan.FromMinutes(3);
            context.CacheVaryByRules.QueryKeys = "*";
            context.Tags.Add(Tag);
            return ValueTask.CompletedTask;
        }

        public ValueTask ServeFromCacheAsync(OutputCacheContext context, CancellationToken ct)
            => ValueTask.CompletedTask;

        public ValueTask ServeResponseAsync(OutputCacheContext context, CancellationToken ct)
        {
            var res = context.HttpContext.Response;
       
       
            if (res.StatusCode != StatusCodes.Status200OK || !StringValues.IsNullOrEmpty(res.Headers.SetCookie))
                context.AllowCacheStorage = false;
            return ValueTask.CompletedTask;
        }
    }
}