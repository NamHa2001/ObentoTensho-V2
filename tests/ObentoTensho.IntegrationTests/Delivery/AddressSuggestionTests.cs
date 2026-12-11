using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ObentoTensho.Contracts.Dtos.Delivery;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Delivery.Abstractions;
using ObentoTensho.IntegrationTests.Auth;
using ObentoTensho.IntegrationTests.Fixtures;

namespace ObentoTensho.IntegrationTests.Delivery;

// Gợi ý địa chỉ giao hàng qua máy chủ: trình duyệt không gọi thẳng dịch vụ bản đồ, ưu tiên quanh quán, chọn gợi ý thì lấy toạ độ
[Collection(SqlServerFixture.CollectionName)]
public sealed class AddressSuggestionTests(SqlServerFixture fixture)
{
    private const string Suggest = "/api/v1/orders/address-suggestions";
    private const string Place = "/api/v1/orders/address-place";
    private const string Session = "phien-12345678";

    [Fact]
    public async Task Go_dia_chi_thi_tra_goi_y_quanh_quan_chon_goi_y_thi_tra_toa_do()
    {
        var search = new FakeSearch();
        using var factory = DeliveryTestHost.Create(fixture.ConnectionString, new DeliveryTestHost.FakeRoutes(), addresses: search);
        using var http = factory.CreateApiClient();

        var response = await http.PostAsJsonAsync(Suggest, new { query = "  12 Nguyễn Huệ ", sessionToken = Session });
        var list = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").EnumerateArray().ToArray();
        Assert.Equal("12 Nguyễn Huệ, Quận 1", list[0].GetProperty("label").GetString());
        Assert.Equal("p1", list[0].GetProperty("placeId").GetString());
        Assert.Equal(("12 Nguyễn Huệ", "10.7769,106.7009", Session), search.Last);

        var place = (await (await http.PostAsJsonAsync(Place, new { placeId = "p1", sessionToken = Session })).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(10.7741, place.GetProperty("latitude").GetDouble());
        Assert.Equal(ErrorCodes.AddressNotFound, await AuthApiClient.ReadErrorCodeAsync(await http.PostAsJsonAsync(Place, new { placeId = "khong-co" })));
    }

    [Fact]
    public async Task Dau_vao_sai_thi_tu_choi_khong_goi_ban_do()
    {
        var search = new FakeSearch();
        using var factory = DeliveryTestHost.Create(fixture.ConnectionString, new DeliveryTestHost.FakeRoutes(), addresses: search);
        using var http = factory.CreateApiClient();

        Assert.Equal(ErrorCodes.ValidationFailed, await AuthApiClient.ReadErrorCodeAsync(await http.PostAsJsonAsync(Suggest, new { query = "ab" })));
        Assert.Equal(ErrorCodes.ValidationFailed, await AuthApiClient.ReadErrorCodeAsync(await http.PostAsJsonAsync(Suggest, new { query = new string('a', 201) })));
        Assert.Equal(ErrorCodes.ValidationFailed, await AuthApiClient.ReadErrorCodeAsync(await http.PostAsJsonAsync(Suggest, new { query = "<script>alert(1)</script>" })));
        Assert.Equal(ErrorCodes.ValidationFailed, await AuthApiClient.ReadErrorCodeAsync(await http.PostAsJsonAsync(Suggest, new { query = "Lê Lợi", sessionToken = "có dấu cách" })));
        Assert.Equal(ErrorCodes.ValidationFailed, await AuthApiClient.ReadErrorCodeAsync(await http.PostAsJsonAsync(Place, new { placeId = "../../admin" })));
        Assert.Equal(0, search.Calls);
    }

    [Fact]
    public async Task Ban_do_loi_thi_bao_tam_thoi_khong_dung_duoc_quan_tat_giao_hang_thi_tu_choi()
    {
        using (var factory = DeliveryTestHost.Create(fixture.ConnectionString, new DeliveryTestHost.FakeRoutes(), addresses: new FakeSearch()))
        using (var http = factory.CreateApiClient())
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await http.PostAsJsonAsync(Suggest, new { query = "google-loi" })).StatusCode);
        }

        var search = new FakeSearch();
        using var off = DeliveryTestHost.Create(fixture.ConnectionString, new DeliveryTestHost.FakeRoutes(), enabled: false, addresses: search);
        using var client = off.CreateApiClient();
        Assert.Equal(ErrorCodes.DeliveryDisabled, await AuthApiClient.ReadErrorCodeAsync(await client.PostAsJsonAsync(Suggest, new { query = "Lê Lợi" })));
        Assert.Equal(0, search.Calls);
    }

    private sealed class FakeSearch : IAddressSearch
    {
        public int Calls { get; private set; }

        public (string Query, string Near, string? Session) Last { get; private set; }

        public Task<IReadOnlyList<AddressSuggestionDto>?> SuggestAsync(string query, string near, string? sessionToken, CancellationToken cancellationToken)
        {
            Calls++;
            Last = (query, near, sessionToken);
            return Task.FromResult<IReadOnlyList<AddressSuggestionDto>?>(query.Contains("google-loi", StringComparison.Ordinal) ? null : [new AddressSuggestionDto($"{query}, Quận 1", "p1", null, null)]);
        }

        public Task<AddressSuggestionDto?> PlaceAsync(string placeId, string? sessionToken, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(string.Equals(placeId, "p1", StringComparison.Ordinal) ? new AddressSuggestionDto("12 Nguyễn Huệ, Quận 1", "p1", 10.7741, 106.7038) : null);
        }
    }
}
