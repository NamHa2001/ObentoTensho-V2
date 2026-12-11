using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ObentoTensho.Infrastructure.Delivery;

namespace ObentoTensho.UnitTests.Delivery;

// Gợi ý địa chỉ giao hàng: Google Places khi có khóa (khóa ở header, cùng phiên gõ), Photon khi chưa có (giữ số nhà khách gõ)
public sealed class AddressSearchTests
{
    private const string Key = "test-maps-key";
    private const string Near = "10.7769,106.7009";
    private const string Session = "phien-12345678";

    private static MapsOptions Options() => new()
    {
        ServerApiKey = Key,
        GooglePlacesBaseUrl = new Uri("https://places.test/v1/"),
        PhotonBaseUrl = new Uri("https://photon.test/"),
    };

    private static GoogleAddressSearch Google(StubHandler handler) =>
        new(new HttpClient(handler), Microsoft.Extensions.Options.Options.Create(Options()), new MemoryCache(new MemoryCacheOptions()), NullLogger<GoogleAddressSearch>.Instance);

    private static PhotonAddressSearch Photon(StubHandler handler) =>
        new(new HttpClient(handler), Microsoft.Extensions.Options.Options.Create(Options()), new MemoryCache(new MemoryCacheOptions()), NullLogger<PhotonAddressSearch>.Instance);

    [Fact]
    public async Task Google_goi_y_theo_phien_go_khoa_o_header_uu_tien_quanh_quan()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """
            {"suggestions":[
              {"placePrediction":{"placeId":"p1","text":{"text":"12 Nguyễn Huệ, Bến Nghé, Quận 1, TP.HCM"}}},
              {"placePrediction":{"placeId":"p2","text":{"text":"12 Nguyễn Huệ, Huế"}}}]}
            """);

        var list = await Google(handler).SuggestAsync("12 Nguyễn Huệ", Near, Session, CancellationToken.None);

        Assert.NotNull(list);
        Assert.Equal(["12 Nguyễn Huệ, Bến Nghé, Quận 1, TP.HCM", "12 Nguyễn Huệ, Huế"], list.Select(s => s.Label), StringComparer.Ordinal);
        Assert.Equal("p1", list[0].PlaceId);
        Assert.Null(list[0].Latitude);
        Assert.Equal("https://places.test/v1/places:autocomplete", handler.Uri);
        Assert.Equal(Key, handler.ApiKey);
        Assert.DoesNotContain(Key, handler.Uri, StringComparison.Ordinal);
        var body = JsonNode.Parse(handler.Body!)!;
        Assert.Equal(Session, body["sessionToken"]!.GetValue<string>());
        Assert.Equal("vn", body["includedRegionCodes"]![0]!.GetValue<string>());
        Assert.Equal(10.7769, body["locationBias"]!["circle"]!["center"]!["latitude"]!.GetValue<double>());
    }

    [Fact]
    public async Task Google_chon_goi_y_thi_lay_toa_do_cung_phien_chi_xin_truong_can_dung()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"formattedAddress":"12 Nguyễn Huệ, Quận 1","location":{"latitude":10.7741,"longitude":106.7038}}""");

        var place = await Google(handler).PlaceAsync("p1", Session, CancellationToken.None);

        Assert.Equal(("12 Nguyễn Huệ, Quận 1", 10.7741, 106.7038), (place!.Label, place.Latitude, place.Longitude));
        Assert.Equal($"https://places.test/v1/places/p1?languageCode=vi&sessionToken={Session}", handler.Uri);
        Assert.Equal("location,formattedAddress", handler.FieldMask);
    }

    [Fact]
    public async Task Google_loi_thi_tra_null_va_cung_cau_hoi_lan_hai_khong_goi_lai()
    {
        Assert.Null(await Google(new StubHandler(HttpStatusCode.Forbidden, """{"error":{"status":"PERMISSION_DENIED"}}""")).SuggestAsync("Lê Lợi", Near, null, CancellationToken.None));

        var handler = new StubHandler(HttpStatusCode.OK, """{"suggestions":[{"placePrediction":{"placeId":"p1","text":{"text":"Lê Lợi, Quận 1"}}}]}""");
        var google = Google(handler);
        await google.SuggestAsync("Lê Lợi", Near, null, CancellationToken.None);
        await google.SuggestAsync("lê lợi", Near, null, CancellationToken.None);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Photon_tim_theo_ten_duong_giu_so_nha_khach_go_co_san_toa_do_chi_lay_o_Viet_Nam()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """
            {"features":[
              {"properties":{"countrycode":"VN","name":"Nguyễn Huệ","street":"Nguyễn Huệ","district":"Quận 1","city":"Thành phố Hồ Chí Minh"},"geometry":{"coordinates":[106.7038,10.7741]}},
              {"properties":{"countrycode":"TH","name":"Nguyen Hue"},"geometry":{"coordinates":[100.5,13.7]}}]}
            """);

        var list = await Photon(handler).SuggestAsync("12 Nguyễn Huệ", Near, null, CancellationToken.None);

        var only = Assert.Single(list!);
        Assert.Equal("12 Nguyễn Huệ, Quận 1, Thành phố Hồ Chí Minh", only.Label);
        Assert.Equal((10.7741, 106.7038), (only.Latitude!.Value, only.Longitude!.Value));
        Assert.StartsWith("https://photon.test/api/?q=Nguy", handler.Uri, StringComparison.Ordinal);
        Assert.Contains("lat=10.776900&lon=106.700900", handler.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Photon_bi_chan_hoac_loi_thi_tra_null()
    {
        Assert.Null(await Photon(new StubHandler(HttpStatusCode.BadGateway, "")).SuggestAsync("Lê Lợi", Near, null, CancellationToken.None));
    }

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        public string? Uri { get; private set; }

        public string? ApiKey { get; private set; }

        public string? FieldMask { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Uri = request.RequestUri?.ToString();
            ApiKey = request.Headers.TryGetValues("x-goog-api-key", out var keys) ? keys.Single() : null;
            FieldMask = request.Headers.TryGetValues("x-goog-fieldmask", out var masks) ? masks.Single() : null;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
