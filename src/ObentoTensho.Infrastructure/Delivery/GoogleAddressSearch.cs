using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ObentoTensho.Contracts.Dtos.Delivery;
using ObentoTensho.Core.Delivery.Abstractions;

namespace ObentoTensho.Infrastructure.Delivery;

// Places API (New): Autocomplete khi khách gõ, Place Details (chỉ location, formattedAddress) khi khách chọn. Cùng sessionToken
// từ lúc gõ tới lúc chọn để Google tính một phiên. Khóa ở header, không nằm trong URL. Kết quả nhớ 1 ngày để đỡ tốn lượt
internal sealed partial class GoogleAddressSearch(
    HttpClient http,
    IOptions<MapsOptions> options,
    IMemoryCache cache,
    ILogger<GoogleAddressSearch> logger) : IAddressSearch
{
    private const double BiasRadiusMeters = 20_000;
    private static readonly TimeSpan CacheFor = TimeSpan.FromDays(1);

    public async Task<IReadOnlyList<AddressSuggestionDto>?> SuggestAsync(string query, string near, string? sessionToken, CancellationToken cancellationToken)
    {
        var cacheKey = $"g-suggest:{near}|{query.ToUpperInvariant()}";
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<AddressSuggestionDto>? cached) && cached is not null)
        {
            return cached;
        }

        var body = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["input"] = query,
            ["languageCode"] = "vi",
            ["includedRegionCodes"] = new[] { "vn" },
        };
        if (sessionToken is not null)
        {
            body["sessionToken"] = sessionToken;
        }

        if (LatLng.TryParse(near, out var lat, out var lng))
        {
            body["locationBias"] = new { circle = new { center = new { latitude = lat, longitude = lng }, radius = BiasRadiusMeters } };
        }

        // "./" để "places:" không bị hiểu là tên giao thức của URL
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Value.GooglePlacesBaseUrl, "./places:autocomplete")) { Content = JsonContent.Create(body) };
        request.Headers.Add("X-Goog-FieldMask", "suggestions.placePrediction.placeId,suggestions.placePrediction.text.text");
        var response = await SendAsync<AutocompleteResponse>(request, cancellationToken);
        if (response is null)
        {
            return null;
        }

        IReadOnlyList<AddressSuggestionDto> list = [.. (response.Suggestions ?? [])
            .Select(s => s.PlacePrediction)
            .Where(p => p is { PlaceId.Length: > 0, Text.Text.Length: > 0 })
            .Select(p => new AddressSuggestionDto(p!.Text!.Text!, p.PlaceId, null, null))];
        cache.Set(cacheKey, list, CacheFor);
        return list;
    }

    public async Task<AddressSuggestionDto?> PlaceAsync(string placeId, string? sessionToken, CancellationToken cancellationToken)
    {
        var cacheKey = $"g-place:{placeId}";
        if (cache.TryGetValue(cacheKey, out AddressSuggestionDto? cached) && cached is not null)
        {
            return cached;
        }

        var query = sessionToken is null ? "?languageCode=vi" : $"?languageCode=vi&sessionToken={Uri.EscapeDataString(sessionToken)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.GooglePlacesBaseUrl, $"places/{Uri.EscapeDataString(placeId)}{query}"));
        request.Headers.Add("X-Goog-FieldMask", "location,formattedAddress");
        var place = await SendAsync<PlaceResponse>(request, cancellationToken);
        if (place?.Location is not { } at || string.IsNullOrWhiteSpace(place.FormattedAddress))
        {
            return null;
        }

        var result = new AddressSuggestionDto(place.FormattedAddress, placeId, at.Latitude, at.Longitude);
        cache.Set(cacheKey, result, CacheFor);
        return result;
    }

    private async Task<T?> SendAsync<T>(HttpRequestMessage request, CancellationToken cancellationToken)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(options.Value.ServerApiKey))
        {
            return null;
        }

        request.Headers.Add("X-Goog-Api-Key", options.Value.ServerApiKey);
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogFailed(logger, (int)response.StatusCode, null);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<T>(cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            LogFailed(logger, 0, ex);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Không lấy được gợi ý địa chỉ từ Google Places (HTTP {Status}).")]
    private static partial void LogFailed(ILogger logger, int status, Exception? exception);

    private sealed record AutocompleteResponse([property: JsonPropertyName("suggestions")] IReadOnlyList<Suggestion>? Suggestions);

    private sealed record Suggestion([property: JsonPropertyName("placePrediction")] Prediction? PlacePrediction);

    private sealed record Prediction([property: JsonPropertyName("placeId")] string? PlaceId, [property: JsonPropertyName("text")] PredictionText? Text);

    private sealed record PredictionText([property: JsonPropertyName("text")] string? Text);

    private sealed record PlaceResponse([property: JsonPropertyName("formattedAddress")] string? FormattedAddress, [property: JsonPropertyName("location")] Point? Location);

    private sealed record Point([property: JsonPropertyName("latitude")] double Latitude, [property: JsonPropertyName("longitude")] double Longitude);
}
