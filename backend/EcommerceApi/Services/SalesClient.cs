using System.Net.Http.Json;

namespace EcommerceApi.Services
{
    public record SoldRecentlyRequest(int Days);

    // Asks OrderService which products were sold recently. Returns null if it is unreachable.
    public class SalesClient
    {
        private readonly HttpClient _http;
        private readonly string _key;

        public SalesClient(HttpClient http, IConfiguration config)
        {
            _http = http;
            _key = config["Internal:Key"] ?? "CHANGE_ME_INTERNAL_KEY";
        }

        public async Task<List<int>?> GetSoldRecentlyAsync(int days, CancellationToken ct)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, "api/internal/sold-recently")
                {
                    Content = JsonContent.Create(new SoldRecentlyRequest(days))
                };
                req.Headers.Add("X-Internal-Key", _key);

                using var res = await _http.SendAsync(req, ct);
                if (!res.IsSuccessStatusCode) return null;
                return await res.Content.ReadFromJsonAsync<List<int>>(cancellationToken: ct);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                Console.WriteLine("ORDER SERVICE UNREACHABLE: " + ex.Message);
                return null;
            }
        }
    }
}