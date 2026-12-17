using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Gaming.Services;
using ObentoTensho.Core.Settings.Domain;
using ObentoTensho.Core.Settings.Services;
using ObentoTensho.IntegrationTests.Auth;
using ObentoTensho.IntegrationTests.Fixtures;
using ObentoTensho.IntegrationTests.Orders;

namespace ObentoTensho.IntegrationTests.Gaming;

// docs/srs/21 §5.1, §6, §14: vé nhận từ đơn hoàn thành, check-in, điểm danh; cấp một lần; hủy đơn thu hồi phần chưa dùng;
// hết hạn; chỉ thành viên đã xác thực email; tắt game thì không cấp. Bật game trong CSDL lúc chạy, tắt lại khi xong
[Collection(SqlServerFixture.CollectionName)]
public sealed class TicketTests : IAsyncLifetime, IDisposable
{
    private readonly SqlServerFixture _fixture;
    private readonly ApiFactory _factory;
    private readonly HttpClient _http;
    private readonly AdminAuthApiClient _admin;

    public TicketTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
        _factory = new ApiFactory(fixture.ConnectionString);
        _http = _factory.CreateApiClient();
        _admin = new AdminAuthApiClient(_factory, fixture);
    }

    public Task InitializeAsync() => SetGameEnabledAsync(true);

    // xUnit gọi DisposeAsync trước Dispose
    public Task DisposeAsync() => SetGameEnabledAsync(false);

    public void Dispose()
    {
        _http.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Don_hoan_thanh_duoc_ve_theo_gia_tri_va_chi_mot_lan()
    {
        await TestSchedule.OpenEveryDayAsync(_fixture);
        var menu = await OrderTestMenu.CreateAsync(_fixture);
        var (userId, token, email) = await MemberAsync();
        var cashier = await _admin.SignInAsync(StaffRole.Manager);

        // (65.000 + 15.000) × 3 = 240.000 ₫ ⇒ 2 vé (1 vé mỗi 100.000 ₫)
        var created = await OrderApiClient.DataOf(await new OrderApiClient(_http).CreateAsync(OrderApiClient.Order([OrderApiClient.Line(menu.Rice, 3, menu.Large)], email: email), token));
        var code = created.GetProperty("order").GetProperty("code").GetString()!;
        await CompleteAsync(cashier, await OrderIdAsync(code));

        var summary = await GetDataAsync(token, "/api/v1/account/tickets");
        Assert.True(summary.GetProperty("gameEnabled").GetBoolean());
        Assert.Equal(2, summary.GetProperty("balance").GetInt32());

        // Cấp lại cho cùng đơn bị bỏ qua (BR-GAM-01)
        Assert.Equal(0, await RunAsync((ledger, ct) => ledger.GrantAsync(userId, TicketTransactionType.Order, code, 2, null, ct)));
        var history = await GetJsonAsync(token, "/api/v1/account/tickets/history?page=1&pageSize=10");
        Assert.Equal(1, history.GetProperty("meta").GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Huy_don_thu_hoi_phan_ve_chua_dung_mot_lan()
    {
        var (userId, _, _) = await MemberAsync();
        Assert.Equal(3, await RunAsync((ledger, ct) => ledger.GrantAsync(userId, TicketTransactionType.Order, "OBT-VE-HUY", 3, null, ct)));

        // Khách đã dùng 2 vé của lần cấp này
        await using (var db = _fixture.CreateContext())
        {
            await db.TicketLots.Where(l => l.UserId == userId).ExecuteUpdateAsync(s => s.SetProperty(l => l.RemainingCount, 1));
        }

        Assert.Equal(1, await RunAsync((ledger, ct) => ledger.RevokeUnusedAsync(userId, TicketTransactionType.Order, "OBT-VE-HUY", ct)));
        Assert.Equal(0, await RunAsync((ledger, ct) => ledger.RevokeUnusedAsync(userId, TicketTransactionType.Order, "OBT-VE-HUY", ct)));

        await using var check = _fixture.CreateContext();
        Assert.Equal(0, await check.TicketLots.Where(l => l.UserId == userId).SumAsync(l => l.RemainingCount));
        Assert.Equal([3, -1], await check.TicketLedger.Where(e => e.UserId == userId).OrderBy(e => e.Id).Select(e => e.Delta).ToListAsync());
    }

    [Fact]
    public async Task Check_in_dat_ban_duoc_mot_ve()
    {
        var (userId, token, _) = await MemberAsync();
        var slotId = await TestSchedule.OpenEveryDayAsync(_fixture);
        var reservationId = await ConfirmedReservationAsync(userId, slotId);
        var staffId = (await _admin.CreateStaffAsync(StaffRole.Reception)).Id;

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var transitions = scope.ServiceProvider.GetRequiredService<Core.Reservations.Services.ReservationTransitions>();
            var reservations = scope.ServiceProvider.GetRequiredService<Core.Reservations.Abstractions.IReservationRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await unitOfWork.InTransactionAsync(async ct =>
            {
                var reservation = await reservations.FindForUpdateAsync(reservationId, ct);
                Assert.True((await transitions.ApplyAsync(reservation!, ReservationStatus.CheckedIn, ReservationActor.Staff, staffId, null, ct)).IsSuccess);
                await unitOfWork.SaveChangesAsync(ct);
                return true;
            }, CancellationToken.None);
        }

        Assert.Equal(1, (await GetDataAsync(token, "/api/v1/account/tickets")).GetProperty("balance").GetInt32());
    }

    [Fact]
    public async Task Diem_danh_cung_luc_nhieu_lan_chi_nhan_mot_lan_moi_ngay()
    {
        var (_, token, _) = await MemberAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => SendAsync(HttpMethod.Post, "/api/v1/account/tickets/daily", token)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var granted = 0;
        foreach (var response in responses)
        {
            granted += (await AdminAuthApiClient.ReadDataAsync(response)).GetProperty("granted").GetInt32();
        }

        Assert.Equal(1, granted);
        var summary = await GetDataAsync(token, "/api/v1/account/tickets");
        Assert.Equal((1, true), (summary.GetProperty("balance").GetInt32(), summary.GetProperty("dailyClaimed").GetBoolean()));
    }

    [Fact]
    public async Task Chua_xac_thuc_email_hoac_quan_tat_game_thi_khong_nhan_ve()
    {
        var (userId, token, _) = await MemberAsync(verifyEmail: false);
        Assert.Equal(ErrorCodes.EmailNotVerified, await ErrorCodeAsync(await SendAsync(HttpMethod.Post, "/api/v1/account/tickets/daily", token)));
        Assert.Equal(0, await RunAsync((ledger, ct) => ledger.GrantAsync(userId, TicketTransactionType.Order, "OBT-CHUA-XAC-THUC", 2, null, ct)));

        var (verifiedId, verifiedToken, _) = await MemberAsync();
        await SetGameEnabledAsync(false);
        Assert.Equal(ErrorCodes.GameDisabled, await ErrorCodeAsync(await SendAsync(HttpMethod.Post, "/api/v1/account/tickets/daily", verifiedToken)));
        Assert.Equal(0, await RunAsync((ledger, ct) => ledger.GrantAsync(verifiedId, TicketTransactionType.Order, "OBT-TAT-GAME", 2, null, ct)));
        Assert.False((await GetDataAsync(verifiedToken, "/api/v1/account/tickets")).GetProperty("gameEnabled").GetBoolean());
    }

    [Fact]
    public async Task Ve_qua_han_khong_con_tinh_va_viec_dinh_ky_ghi_het_han()
    {
        var (userId, token, _) = await MemberAsync();
        await RunAsync((ledger, ct) => ledger.GrantAsync(userId, TicketTransactionType.Order, "OBT-VE-CU", 2, null, ct));
        await RunAsync((ledger, ct) => ledger.GrantAsync(userId, TicketTransactionType.CheckIn, "OBT-VE-MOI", 1, null, ct));
        await using (var db = _fixture.CreateContext())
        {
            var old = await db.TicketLedger.Where(e => e.UserId == userId && e.ReferenceId == "OBT-VE-CU").Select(e => e.Id).SingleAsync();
            await db.TicketLots.Where(l => l.LedgerId == old).ExecuteUpdateAsync(s => s.SetProperty(l => l.ExpiresAtUtc, DateTime.UtcNow.AddMinutes(-1)));
        }

        Assert.Equal(1, (await GetDataAsync(token, "/api/v1/account/tickets")).GetProperty("balance").GetInt32());

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var job = scope.ServiceProvider.GetServices<IRecurringJob>().OfType<TicketExpiryJob>().Single();
            Assert.True(await job.RunAsync(CancellationToken.None) >= 2);
        }

        await using var check = _fixture.CreateContext();
        var expired = await check.TicketLedger.SingleAsync(e => e.UserId == userId && e.Type == TicketTransactionType.Expired);
        Assert.Equal(-2, expired.Delta);
        Assert.Equal(1, await check.TicketLots.Where(l => l.UserId == userId).SumAsync(l => l.RemainingCount));
    }

    private async Task SetGameEnabledAsync(bool enabled)
    {
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            // Lần đầu tạo scope là lúc host khởi động và seed đủ khóa cài đặt
            await scope.ServiceProvider.GetRequiredService<SettingsSeeder>().RefreshAsync(CancellationToken.None);
        }

        await using (var db = _fixture.CreateContext())
        {
            await db.SystemSettings.Where(s => s.Key == SettingKeys.GameEnabled).ExecuteUpdateAsync(s => s.SetProperty(x => x.Value, enabled ? "true" : "false"));
        }

        await using var refresh = _factory.Services.CreateAsyncScope();
        await refresh.ServiceProvider.GetRequiredService<SettingsSeeder>().RefreshAsync(CancellationToken.None);
    }

    private async Task<(Guid Id, string Token, string Email)> MemberAsync(bool verifyEmail = true)
    {
        var email = AuthApiClient.NewEmail();
        var (token, _) = await new AuthApiClient(_http).RegisterAndLoginAsync(email);
        await using var db = _fixture.CreateContext();
        var id = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        if (verifyEmail)
        {
            await db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsEmailVerified, true));
        }

        return (id, token, email);
    }

    private async Task<int> RunAsync(Func<TicketLedger, CancellationToken, Task<int>> action)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var ledger = scope.ServiceProvider.GetRequiredService<TicketLedger>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        return await unitOfWork.InTransactionAsync(async ct =>
        {
            var result = await action(ledger, ct);
            await unitOfWork.SaveChangesAsync(ct);
            return result;
        }, CancellationToken.None);
    }

    private async Task<Guid> OrderIdAsync(string code)
    {
        await using var db = _fixture.CreateContext();
        return await db.Orders.Where(o => o.OrderCode == code).Select(o => o.Id).SingleAsync();
    }

    private async Task CompleteAsync(string token, Guid id)
    {
        const string admin = "/api/v1/admin/orders";
        Assert.Equal(HttpStatusCode.OK, (await _admin.SendAsync(HttpMethod.Patch, $"{admin}/{id}/contact-confirmed", token, new { note = (string?)null })).StatusCode);
        foreach (var (from, to) in new[] { ("pending", "preparing"), ("preparing", "ready") })
        {
            Assert.Equal(HttpStatusCode.OK, (await _admin.SendAsync(HttpMethod.Patch, $"{admin}/{id}/status", token, new { expectedStatus = from, status = to })).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await _admin.SendAsync(HttpMethod.Patch, $"{admin}/{id}/payment", token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _admin.SendAsync(HttpMethod.Patch, $"{admin}/{id}/status", token, new { expectedStatus = "ready", status = "completed" })).StatusCode);
    }

    private async Task<Guid> ConfirmedReservationAsync(Guid userId, int slotId)
    {
        await using var db = _fixture.CreateContext();
        var tomorrow = TestSchedule.Tomorrow;
        var reservation = new Core.Reservations.Domain.Reservation
        {
            ReservationCode = Core.Reservations.Domain.ReservationCodes.New(),
            DailySeq = 0,
            UserId = userId,
            GuestName = "Thành viên",
            GuestPhone = "+84" + OrderApiClient.NewPhone()[1..],
            Lang = "vi",
            ReservedDate = tomorrow,
            ReservedTime = new TimeOnly(12, 0),
            ReservedAtUtc = tomorrow.ToDateTime(new TimeOnly(5, 0), DateTimeKind.Utc),
            SlotId = slotId,
            AdultCount = 2,
            Status = ReservationStatus.Confirmed,
            ContactConfirmedAtUtc = DateTime.UtcNow,
            CreatedAtUtc = DateTime.UtcNow,
        };
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();
        return reservation.Id;
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return _http.SendAsync(request);
    }

    private async Task<JsonElement> GetJsonAsync(string token, string path) =>
        await (await SendAsync(HttpMethod.Get, path, token)).Content.ReadFromJsonAsync<JsonElement>();

    private async Task<JsonElement> GetDataAsync(string token, string path) => (await GetJsonAsync(token, path)).GetProperty("data");

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errorCode").GetString();
}
