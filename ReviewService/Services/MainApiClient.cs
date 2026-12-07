namespace ReviewService.Services
{
    public record ReviewCheck(bool ProductExists, bool HasPurchased, string UserName);
    public record PurchaseReply(bool HasPurchased);

    // Asks the main API (product, name) and OrderService (purchase). Forwards the user's token.
    public class MainApiClient
    {
        private readonly HttpClient _http;
        private readonly IHttpContextAccessor _ctx;
        private readonly string _orderBaseUrl;

        public MainApiClient(HttpClient http, IHttpContextAccessor ctx, IConfiguration config)
        {
            _http = http;
            _ctx = ctx;
            _orderBaseUrl = config["OrderService:BaseUrl"] ?? "http://localhost:5400/";
        }

        private HttpRequestMessage Get(string url)
        {
            var req = new HttpRequestMessage(HttpMethod.Get, url);
            var auth = _ctx.HttpContext?.Request.Headers.Authorization.ToString();
            if (!string.IsNullOrEmpty(auth))
                req.Headers.TryAddWithoutValidation("Authorization", auth);
            return req;
        }

        private static readonly System.Text.Json.JsonSerializerOptions Opts =
            new() { PropertyNameCaseInsensitive = true };

        public async Task<ReviewCheck?> CheckAsync(int productId)
        {
            try
            {
                // 1. product exists + reviewer name: main API
                using var req1 = Get($"api/internal/review-check/{productId}");
                using var res1 = await _http.SendAsync(req1);
                if (!res1.IsSuccessStatusCode) return null;
                var main = await res1.Content.ReadFromJsonAsync<ReviewCheck>(Opts);
                if (main == null) return null;

                // 2. purchase check: OrderService
                using var req2 = Get(_orderBaseUrl.TrimEnd('/') + $"/api/internal/purchase-check/{productId}");
                using var res2 = await _http.SendAsync(req2);
                if (!res2.IsSuccessStatusCode) return null;
                var purchase = await res2.Content.ReadFromJsonAsync<PurchaseReply>(Opts);

                return main with { HasPurchased = purchase?.HasPurchased == true };
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                Console.WriteLine("SERVICE UNREACHABLE: " + ex.Message);
                return null;
            }
        }
    }
}