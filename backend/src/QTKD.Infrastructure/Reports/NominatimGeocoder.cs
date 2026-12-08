using System.Globalization;
using System.Net.Http.Json;
using QTKD.Application.Common.Interfaces;

namespace QTKD.Infrastructure.Reports;

/// <summary>OpenStreetMap Nominatim search, limited to Vietnam and to one request per second across the process.</summary>
public sealed class NominatimGeocoder(HttpClient http, TimeProvider clock) : IAreaGeocoder
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTimeOffset last = DateTimeOffset.MinValue;

    public async Task<string?> CoordinatesAsync(string address, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var wait = last.AddSeconds(1.1) - clock.GetUtcNow();
            if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
            last = clock.GetUtcNow();
            var query = $"search?format=jsonv2&limit=1&countrycodes=vn&accept-language=vi&q={Uri.EscapeDataString(address)}";
            var places = await http.GetFromJsonAsync<Place[]>(query, ct);
            if (places is not [var place, ..]) return null;
            if (!double.TryParse(place.Lat, CultureInfo.InvariantCulture, out var lat) ||
                !double.TryParse(place.Lon, CultureInfo.InvariantCulture, out var lng)) return null;
            return string.Create(CultureInfo.InvariantCulture, $"{lat:0.#####}, {lng:0.#####}");
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException && !ct.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            Gate.Release();
        }
    }

    private sealed record Place(string Lat, string Lon);
}
