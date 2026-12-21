using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Gaming.Domain;
using ObentoTensho.Core.Settings.Domain;
using ObentoTensho.Core.Settings.Services;
using ObentoTensho.IntegrationTests.Auth;
using ObentoTensho.IntegrationTests.Fixtures;

namespace ObentoTensho.IntegrationTests.Gaming;

// docs/srs/21 §5.6, BR-GAM-06: quán tặng vé có lý do (giới hạn mỗi lần, ghi audit); duyệt ván bị gắn cờ thì ván lên
// bảng xếp hạng, loại thì không; ván đã duyệt không duyệt lại được. Thu ngân không có quyền Games
[Collection(SqlServerFixture.CollectionName)]
public sealed class AdminGameTests : IAsyncLifetime, IDisposable
{
    private const string Start = "/api/v1/games/" + SushiCatch.Key + "/sessions";

    private readonly SqlServerFixture _fixture;
    private readonly ApiFactory _factory;
    private readonly HttpClient _http;
    private readonly AdminAuthApiClient _admin;

    public AdminGameTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
        _factory = new ApiFactory(fixture.ConnectionString);
        _http = _factory.CreateApiClient();
        _admin = new AdminAuthApiClient(_factory, fixture);
    }

    public Task InitializeAsync() => SetGameEnabledAsync(true);

    public Task DisposeAsync() => SetGameEnabledAsync(false);

    public void Dispose()
    {
        _http.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Quan_tang_ve_co_ly_do_gioi_han_moi_lan_va_ghi_audit()
    {
        var (userId, _) = await MemberAsync(verified: true);
        var manager = await _admin.SignInAsync(StaffRole.Manager);
        var path = $"/api/v1/admin/customers/{userId}/tickets";

        var summary = await DataAsync(await _admin.SendAsync(HttpMethod.Post, path, manager, new { count = 3, reason = "Khách quen dịp sinh nhật" }));
        Assert.Equal(3, summary.GetProperty("balance").GetInt32());

        Assert.Equal(ErrorCodes.ValidationFailed, await ErrorCodeAsync(await _admin.SendAsync(HttpMethod.Post, path, manager, new { count = 11, reason = "Quá giới hạn" })));
        Assert.Equal(ErrorCodes.ValidationFailed, await ErrorCodeAsync(await _admin.SendAsync(HttpMethod.Post, path, manager, new { count = 1, reason = " " })));

        var (unverified, _) = await MemberAsync(verified: false);
        Assert.Equal(ErrorCodes.EmailNotVerified, await ErrorCodeAsync(await _admin.SendAsync(HttpMethod.Post, $"/api/v1/admin/customers/{unverified}/tickets", manager, new { count = 1, reason = "Thử" })));

        var cashier = await _admin.SignInAsync(StaffRole.Cashier);
        Assert.Equal(HttpStatusCode.Forbidden, (await _admin.SendAsync(HttpMethod.Post, path, cashier, new { count = 1, reason = "Không có quyền" })).StatusCode);

        await using var db = _fixture.CreateContext();
        var entry = await db.TicketLedger.SingleAsync(e => e.UserId == userId);
        Assert.Equal((3, TicketTransactionType.Admin, "Khách quen dịp sinh nhật"), (entry.Delta, entry.Type, entry.Note));
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "tickets.granted" && a.EntityId == userId.ToString()));
    }

    [Fact]
    public async Task Duyet_van_bi_gan_co_thi_len_bang_xep_hang_loai_thi_khong()
    {
        var (_, token) = await MemberAsync(verified: true, tickets: 2);
        var approveId = await FlaggedAsync(token);
        var manager = await _admin.SignInAsync(StaffRole.Manager);

        var queue = await _admin.SendAsync(HttpMethod.Get, "/api/v1/admin/games/sessions?status=flagged&pageSize=100", manager);
        var rows = (await queue.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").EnumerateArray().ToList();
        Assert.Contains(rows, r => r.GetProperty("id").GetGuid() == approveId && string.Equals(r.GetProperty("reason").GetString(), "too-fast", StringComparison.Ordinal));

        var approved = await DataAsync(await _admin.SendAsync(HttpMethod.Post, $"/api/v1/admin/games/sessions/{approveId}/approve", manager));
        Assert.Equal("accepted", approved.GetProperty("status").GetString());
        var me = (await LeaderboardAsync(token)).GetProperty("me");
        Assert.Equal(approved.GetProperty("score").GetInt32(), me.GetProperty("score").GetInt32());

        // Ván đã duyệt không duyệt lại được; ván bị loại không lên bảng
        Assert.Equal(ErrorCodes.InvalidTransition, await ErrorCodeAsync(await _admin.SendAsync(HttpMethod.Post, $"/api/v1/admin/games/sessions/{approveId}/reject", manager)));

        var (_, other) = await MemberAsync(verified: true, tickets: 1);
        var rejectId = await FlaggedAsync(other);
        Assert.Equal("rejected", (await DataAsync(await _admin.SendAsync(HttpMethod.Post, $"/api/v1/admin/games/sessions/{rejectId}/reject", manager))).GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, (await LeaderboardAsync(other)).GetProperty("me").ValueKind);
    }

    // Mở lượt rồi nộp ngay: điểm khớp nhưng nhanh hơn thời lượng ván nên bị gắn cờ
    private async Task<Guid> FlaggedAsync(string token)
    {
        var session = await DataAsync(await SendAsync(HttpMethod.Post, Start, token));
        var id = session.GetProperty("sessionId").GetGuid();
        // Không chuyển khay: luôn hợp lệ với mọi seed
        var score = SushiCatch.Replay((uint)session.GetProperty("seed").GetInt64(), [])!.Score;
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/games/sessions/{id}/submit") { Content = JsonContent.Create(new { score, moves = Array.Empty<int>() }) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("Idempotency-Key", "nhanh");
        Assert.Equal("flagged", (await DataAsync(await _http.SendAsync(request))).GetProperty("status").GetString());
        return id;
    }

    private async Task<JsonElement> LeaderboardAsync(string token) =>
        await DataAsync(await SendAsync(HttpMethod.Get, $"/api/v1/games/{SushiCatch.Key}/leaderboard", token));

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _http.SendAsync(request);
    }

    private async Task<(Guid Id, string Token)> MemberAsync(bool verified, int tickets = 0)
    {
        var email = AuthApiClient.NewEmail();
        var (token, _) = await new AuthApiClient(_http).RegisterAndLoginAsync(email);
        await using var db = _fixture.CreateContext();
        var id = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        await db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsEmailVerified, verified));
        if (tickets > 0)
        {
            var manager = await _admin.SignInAsync(StaffRole.Manager);
            await DataAsync(await _admin.SendAsync(HttpMethod.Post, $"/api/v1/admin/customers/{id}/tickets", manager, new { count = tickets, reason = "Vé thử" }));
        }

        return (id, token);
    }

    private async Task SetGameEnabledAsync(bool enabled)
    {
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SettingsSeeder>().RefreshAsync(CancellationToken.None);
        }

        await using (var db = _fixture.CreateContext())
        {
            await db.SystemSettings.Where(s => s.Key == SettingKeys.GameEnabled).ExecuteUpdateAsync(s => s.SetProperty(x => x.Value, enabled ? "true" : "false"));
        }

        await using var refresh = _factory.Services.CreateAsyncScope();
        await refresh.ServiceProvider.GetRequiredService<SettingsSeeder>().RefreshAsync(CancellationToken.None);
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
    }

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errorCode").GetString();
}
