using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.IntegrationTests.Auth;
using ObentoTensho.IntegrationTests.Fixtures;

namespace ObentoTensho.IntegrationTests.Gaming;

// BR-GAM-10: biệt danh duy nhất không phân biệt hoa thường, chặn từ cấm/số điện thoại, đổi tối đa 30 ngày một lần
[Collection(SqlServerFixture.CollectionName)]
public sealed class NicknameTests : IDisposable
{
    private readonly SqlServerFixture _fixture;
    private readonly ApiFactory _factory;
    private readonly HttpClient _http;

    public NicknameTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
        _factory = new ApiFactory(fixture.ConnectionString);
        _http = _factory.CreateApiClient();
    }

    public void Dispose()
    {
        _http.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Dat_bi_danh_trung_bi_chan_va_doi_lai_phai_doi_30_ngay()
    {
        var (firstId, first) = await MemberAsync();
        var (_, second) = await MemberAsync();
        var name = "Mèo Ú " + Random.Shared.Next(1000, 9999);

        var set = await PutAsync(first, $"  {name.Replace(" ", "  ", StringComparison.Ordinal)} ");
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);
        var data = (await set.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(name, data.GetProperty("nickname").GetString());
        Assert.Equal(JsonValueKind.String, data.GetProperty("nextChangeAtUtc").ValueKind);

        // Không phân biệt hoa thường
        Assert.Equal(ErrorCodes.NicknameTaken, await ErrorCodeAsync(await PutAsync(second, name.ToUpperInvariant())));

        // Gửi lại đúng tên: không tính là đổi; tên khác trong 30 ngày: bị chặn
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(first, name)).StatusCode);
        Assert.Equal(ErrorCodes.NicknameLocked, await ErrorCodeAsync(await PutAsync(first, "Tên Mới Toanh")));

        await using (var db = _fixture.CreateContext())
        {
            await db.Users.Where(u => u.Id == firstId).ExecuteUpdateAsync(s => s.SetProperty(u => u.NicknameChangedAtUtc, DateTime.UtcNow.AddDays(-31)));
        }

        var renamed = "Tên Mới " + Random.Shared.Next(1000, 9999);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(first, renamed)).StatusCode);

        // Tên cũ được nhả ra cho người khác
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(second, name)).StatusCode);
    }

    [Theory]
    [InlineData("ab", FieldErrorCodes.TooShort)]
    [InlineData("Một cái tên dài quá hai mươi ký tự", FieldErrorCodes.TooLong)]
    [InlineData("tên<script>", FieldErrorCodes.InvalidFormat)]
    [InlineData("Admin Tensho", FieldErrorCodes.NotAllowed)]
    [InlineData("Gọi 0912345678", FieldErrorCodes.NotAllowed)]
    public async Task Bi_danh_sai_quy_tac_bi_tu_choi(string nickname, string fieldError)
    {
        var (_, token) = await MemberAsync();

        var response = await PutAsync(token, nickname);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(fieldError, body.GetProperty("errors").GetProperty("nickname")[0].GetString());
    }

    private async Task<(Guid Id, string Token)> MemberAsync()
    {
        var email = AuthApiClient.NewEmail();
        var (token, _) = await new AuthApiClient(_http).RegisterAndLoginAsync(email);
        await using var db = _fixture.CreateContext();
        return (await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync(), token);
    }

    private Task<HttpResponseMessage> PutAsync(string token, string nickname)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/account/nickname") { Content = JsonContent.Create(new { nickname }) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _http.SendAsync(request);
    }

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errorCode").GetString();
}
