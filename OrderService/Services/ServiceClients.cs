using System.Net.Http.Json;
using System.Text.Json;

namespace OrderService.Services
{
    public record SnapshotItem(int CartItemId, int ProductId, string Name, decimal Price, int Quantity, int Stock);
    public record SnapshotAddress(string FullName, string Phone, string Line1, string? Line2,
                                  string City, string State, string Pincode);
    public record Snapshot(List<SnapshotItem> Items, SnapshotAddress? Address);
    public record CouponReply(bool Valid, string Message, string? Code, int? CouponId,
                              decimal SubTotal, decimal Discount, decimal Total);

    static class Json
    {
        public static readonly JsonSerializerOptions Opts = new() { PropertyNameCaseInsensitive = true };
    }

    // Talks to the main API: cart, products, addresses.
    public class MainApiClient
    {
        private readonly HttpClient _http;
        private readonly IHttpContextAccessor _ctx;

        public MainApiClient(HttpClient http, IHttpContextAccessor ctx)
        {
            _http = http;
            _ctx = ctx;
        }

        public async Task<Snapshot?> GetSnapshotAsync(List<int>? cartItemIds, int addressId)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, "api/internal/order/snapshot")
                {
                    Content = JsonContent.Create(new { CartItemIds = cartItemIds, AddressId = addressId })
                };
                var auth = _ctx.HttpContext?.Request.Headers.Authorization.ToString();
                if (!string.IsNullOrEmpty(auth)) req.Headers.TryAddWithoutValidation("Authorization", auth);

                using var res = await _http.SendAsync(req);
                if (!res.IsSuccessStatusCode) return null;
                return await res.Content.ReadFromJsonAsync<Snapshot>(Json.Opts);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                Console.WriteLine("MAIN API UNREACHABLE: " + ex.Message);
                return null;
            }
        }
    }

    // Talks to CouponService (validate only; redeeming now happens through RabbitMQ).
    public class CouponClient
    {
        private readonly HttpClient _http;
        private readonly IHttpContextAccessor _ctx;

        public CouponClient(HttpClient http, IHttpContextAccessor ctx)
        {
            _http = http;
            _ctx = ctx;
        }

        // Returns null if CouponService can't be reached.
        public async Task<CouponReply?> ValidateAsync(string code, decimal subTotal)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, "api/coupon/validate")
                {
                    Content = JsonContent.Create(new { Code = code, SubTotal = subTotal })
                };
                var auth = _ctx.HttpContext?.Request.Headers.Authorization.ToString();
                if (!string.IsNullOrEmpty(auth)) req.Headers.TryAddWithoutValidation("Authorization", auth);

                using var res = await _http.SendAsync(req);
                if (!res.IsSuccessStatusCode) return null;
                return await res.Content.ReadFromJsonAsync<CouponReply>(Json.Opts);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                Console.WriteLine("COUPON SERVICE UNREACHABLE: " + ex.Message);
                return null;
            }
        }
    }
}