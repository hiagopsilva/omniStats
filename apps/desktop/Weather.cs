using System.Globalization;
using System.Text.Json;

namespace OmniStats;
sealed record Forecast(double Temp, double Max, double Min, int Code, DateTimeOffset Updated);
sealed class Weather(double lat, double lon) : IDisposable {
    readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(15) };
    Forecast? latest;
    public Forecast? Current {
        get {
            var value = Volatile.Read(ref latest);
            return value is not null && DateTimeOffset.UtcNow - value.Updated < TimeSpan.FromHours(1) ? value : null;
        }
    }
    public async Task RunAsync(CancellationToken token) {
        var url = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1");
        while (!token.IsCancellationRequested) {
            var interval = TimeSpan.FromMinutes(30);
            try {
                using var response = await client.GetAsync(url, token);
                response.EnsureSuccessStatusCode();
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
                var current = json.RootElement.GetProperty("current");
                var daily = json.RootElement.GetProperty("daily");
                Volatile.Write(ref latest, new Forecast(current.GetProperty("temperature_2m").GetDouble(), daily.GetProperty("temperature_2m_max")[0].GetDouble(), daily.GetProperty("temperature_2m_min")[0].GetDouble(), current.GetProperty("weather_code").GetInt32(), DateTimeOffset.UtcNow));
            } catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
              catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or IndexOutOfRangeException) {
                Console.Error.WriteLine($"Weather: {e.Message}; retrying in 5 min");
                interval = TimeSpan.FromMinutes(5);
            }
            try { await Task.Delay(interval, token); } catch (OperationCanceledException) { break; }
        }
    }
    public void Dispose() => client.Dispose();
}
