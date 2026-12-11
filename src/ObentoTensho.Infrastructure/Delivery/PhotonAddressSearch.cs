using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ObentoTensho.Contracts.Dtos.Delivery;
using ObentoTensho.Core.Delivery.Abstractions;

namespace ObentoTensho.Infrastructure.Delivery;

// Chưa có khóa Google: gợi ý từ Photon (dữ liệu OpenStreetMap, miễn phí), gọi từ máy chủ vì nhà mạng trong nước chặn Photon
// ở trình duyệt khách. Bản đồ VN hầu như chưa có số nhà: "12 Nguyễn Huệ" thì tìm theo tên đường rồi giữ số nhà khách gõ trong
// gợi ý; ghim đặt ở con đường, khách kéo tới đúng cửa nhà. Gợi ý đã có toạ độ nên không cần PlaceAsync
internal sealed partial class PhotonAddressSearch(
    HttpClient http,
    IOptions<MapsOptions> options,
    IMemoryCache cache,
    ILogger<PhotonAddressSearch> logger) : IAddressSearch
{
    private const int Limit = 5;

    // Chưa có toạ độ quán thì ưu tiên quanh trung tâm TP.HCM
    private const double FallbackLat = 10.7769;
    private const double FallbackLng = 106.7009;
    private static readonly TimeSpan CacheFor = TimeSpan.FromDays(1);

    public async Task<IReadOnlyList<AddressSuggestionDto>?> SuggestAsync(string query, string near, string? sessionToken, CancellationToken cancellationToken)
    {
        if (!LatLng.TryParse(near, out var lat, out var lng))
        {
            (lat, lng) = (FallbackLat, FallbackLng);
        }

        var cacheKey = string.Create(CultureInfo.InvariantCulture, $"photon:{lat:F3},{lng:F3}|{query.ToUpperInvariant()}");
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<AddressSuggestionDto>? cached) && cached is not null)
        {
            return cached;
        }

        var house = HouseNumber().Match(query);
        var text = house.Success ? house.Groups["street"].Value : query;
        var path = string.Create(CultureInfo.InvariantCulture, $"api/?q={Uri.EscapeDataString(text)}&limit={Limit + 3}&lang=default&lat={lat:F6}&lon={lng:F6}&bbox=102,8,110,24");
        try
        {
            using var response = await http.GetAsync(new Uri(options.Value.PhotonBaseUrl, path), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogFailed(logger, (int)response.StatusCode, null);
                return null;
            }

            var body = await response.Content.ReadFromJsonAsync<PhotonResponse>(cancellationToken);
            var labels = new HashSet<string>(StringComparer.Ordinal);
            var list = new List<AddressSuggestionDto>();
            foreach (var feature in (body?.Features ?? []).Where(f => string.Equals(Prop(f, "countrycode"), "VN", StringComparison.OrdinalIgnoreCase)))
            {
                var label = Label(feature);
                if (house.Success && Prop(feature, "housenumber") is null)
                {
                    label = $"{house.Groups["house"].Value} {label}";
                }

                if (label.Length > 0 && feature.Geometry?.Coordinates is [var x, var y, ..] && labels.Add(label))
                {
                    list.Add(new AddressSuggestionDto(label, null, y, x));
                }
            }

            IReadOnlyList<AddressSuggestionDto> result = [.. list.Take(Limit)];
            cache.Set(cacheKey, result, CacheFor);
            return result;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            LogFailed(logger, 0, ex);
            return null;
        }
    }

    public Task<AddressSuggestionDto?> PlaceAsync(string placeId, string? sessionToken, CancellationToken cancellationToken) =>
        Task.FromResult<AddressSuggestionDto?>(null);

    // Tên địa điểm (nếu khác tên đường), số nhà + đường, quận, thành phố; tên địa phương tiếng Việt (lang=default)
    private static string Label(Feature f)
    {
        var street = string.Join(' ', new[] { Prop(f, "housenumber"), Prop(f, "street") }.Where(v => v is not null));
        var name = Prop(f, "name");
        string?[] parts = [string.Equals(name, Prop(f, "street"), StringComparison.Ordinal) ? null : name, street, Prop(f, "district"), Prop(f, "city") ?? Prop(f, "state")];
        return string.Join(", ", parts.Where(v => !string.IsNullOrWhiteSpace(v)).Distinct(StringComparer.Ordinal));
    }

    private static string? Prop(Feature f, string key) =>
        f.Properties is { } p && p.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;

    [GeneratedRegex(@"^(?:số\s*)?(?<house>\d+[\w/-]*)\s+(?<street>.{3,})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, 100)]
    private static partial Regex HouseNumber();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Không lấy được gợi ý địa chỉ từ Photon (HTTP {Status}).")]
    private static partial void LogFailed(ILogger logger, int status, Exception? exception);

    private sealed record PhotonResponse([property: JsonPropertyName("features")] IReadOnlyList<Feature>? Features);

    private sealed record Feature(
        [property: JsonPropertyName("properties")] Dictionary<string, JsonElement>? Properties,
        [property: JsonPropertyName("geometry")] Geometry? Geometry);

    private sealed record Geometry([property: JsonPropertyName("coordinates")] IReadOnlyList<double>? Coordinates);
}
