using System.Net.Http.Json;
using System.Text.Json;

namespace EcommerceApi.Services
{
    public record RatingInfo(int ProductId, int Count, double Average);

    // Asks ReviewService for ratings. Returns null if ReviewService is unreachable.
    public class RatingClient
    {
        private readonly HttpClient _http;
        private readonly string _key;

        public RatingClient(HttpClient http, IConfiguration config)
        {
            _http = http;
            _key = config["Internal:Key"] ?? "CHANGE_ME_INTERNAL_KEY";
        }

        public async Task<Dictionary<int, RatingInfo>?> GetAsync(IEnumerable<int> productIds)
        {
            var ids = productIds.Distinct().ToList();
            if (ids.Count == 0) return new Dictionary<int, RatingInfo>();

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, "api/internal/ratings")
                {
                    Content = JsonContent.Create(new { ProductIds = ids })
                };
                req.Headers.Add("X-Internal-Key", _key);

                using var res = await _http.SendAsync(req);
                if (!res.IsSuccessStatusCode) return null;

                var list = await res.Content.ReadFromJsonAsync<List<RatingInfo>>(
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                return list?.ToDictionary(r => r.ProductId);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                Console.WriteLine("REVIEW SERVICE UNREACHABLE: " + ex.Message);
                return null;
            }
        }
    }
}