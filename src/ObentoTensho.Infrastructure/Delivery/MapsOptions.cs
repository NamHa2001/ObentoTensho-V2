namespace ObentoTensho.Infrastructure.Delivery;

// Google Maps Platform: khóa phía máy chủ (chỉ bật Routes API và Places API (New)), đặt qua cấu hình bí mật.
// Trống ⇒ dùng OpenStreetMap: Nominatim tìm toạ độ theo địa chỉ, OSRM tính quãng đường, Photon gợi ý địa chỉ (dịch vụ công cộng miễn phí).
public sealed class MapsOptions
{
    public const string SectionName = "Maps";

    public string? ServerApiKey { get; set; }

    public Uri NominatimBaseUrl { get; set; } = new("https://nominatim.openstreetmap.org/");

    public Uri OsrmBaseUrl { get; set; } = new("https://router.project-osrm.org/");

    public Uri PhotonBaseUrl { get; set; } = new("https://photon.komoot.io/");

    public Uri GooglePlacesBaseUrl { get; set; } = new("https://places.googleapis.com/v1/");
}
