using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Gaming.Domain;
using ObentoTensho.Core.Gaming.Services;
using ObentoTensho.Core.Settings.Domain;
using ObentoTensho.Core.Settings.Services;
using ObentoTensho.IntegrationTests.Auth;
using ObentoTensho.IntegrationTests.Fixtures;

namespace ObentoTensho.IntegrationTests.Gaming;

// docs/srs/21 §5.2, §14: mở lượt trừ một vé; nộp điểm một lần, máy chủ phát lại để chấm; bấm nhiều lần cùng lúc chỉ mở
// một lượt; giới hạn lượt/ngày; lượt quá hạn bị đóng. Thời gian chơi giả lập bằng cách lùi StartedAtUtc trong CSDL
[Collection(SqlServerFixture.CollectionName)]
public sealed class GameSessionTests : IAsyncLifetime, IDisposable
{
    private const string Start = "/api/v1/games/" + SushiCatch.Key + "/sessions";
    private static readonly int[] Moves = [5, 0, 40, 4, 80, 1, 120, 3, 200, 2, 300, 0, 500, 4];

    private readonly SqlServerFixture _fixture;
    private readonly ApiFactory _factory;
    private readonly HttpClient _http;

    public GameSessionTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
        _factory = new ApiFactory(fixture.ConnectionString);
        _http = _factory.CreateApiClient();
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
    public async Task Mo_luot_tru_mot_ve_nop_diem_khop_duoc_chap_nhan_mot_lan()
    {
        var (userId, token) = await MemberAsync(tickets: 2);

        var session = await DataAsync(await PostAsync(Start, token));
        Assert.Equal(1, session.GetProperty("ticketsLeft").GetInt32());
        var id = session.GetProperty("sessionId").GetGuid();
        var moves = MovesFor(session);
        var expected = SushiCatch.Replay((uint)session.GetProperty("seed").GetInt64(), moves)!;
        await PlayedForAsync(id, TimeSpan.FromSeconds(61));

        var result = await DataAsync(await SubmitAsync(token, id, "khoa-1", expected.Score, moves));
        Assert.Equal(("accepted", expected.Score), (result.GetProperty("status").GetString(), result.GetProperty("score").GetInt32()));

        // Gửi lại cùng khóa nhận đúng kết quả cũ; khóa khác bị từ chối (BR-GAM-03)
        var again = await DataAsync(await SubmitAsync(token, id, "khoa-1", expected.Score + 50, moves));
        Assert.Equal(expected.Score, again.GetProperty("score").GetInt32());
        Assert.Equal(ErrorCodes.GameSessionClosed, await ErrorCodeAsync(await SubmitAsync(token, id, "khoa-2", expected.Score, moves)));

        await using var db = _fixture.CreateContext();
        var spend = await db.TicketLedger.SingleAsync(e => e.UserId == userId && e.Type == TicketTransactionType.Spend);
        Assert.Equal((-1, id.ToString("N")), (spend.Delta, spend.ReferenceId));
    }

    [Fact]
    public async Task Diem_sai_bi_tu_choi_nop_nhanh_hon_thoi_luong_van_bi_gan_co()
    {
        var (_, token) = await MemberAsync(tickets: 2);

        var first = await DataAsync(await PostAsync(Start, token));
        var firstId = first.GetProperty("sessionId").GetGuid();
        var firstMoves = MovesFor(first);
        var real = SushiCatch.Replay((uint)first.GetProperty("seed").GetInt64(), firstMoves)!.Score;
        await PlayedForAsync(firstId, TimeSpan.FromSeconds(61));
        var rejected = await DataAsync(await SubmitAsync(token, firstId, "sai-diem", real + 10, firstMoves));
        Assert.Equal(("rejected", GameSessionService.ReasonScoreMismatch), (rejected.GetProperty("status").GetString(), rejected.GetProperty("reason").GetString()));

        // Ván 60 giây mà nộp ngay sau khi mở
        var second = await DataAsync(await PostAsync(Start, token));
        var secondId = second.GetProperty("sessionId").GetGuid();
        var secondMoves = MovesFor(second);
        var score = SushiCatch.Replay((uint)second.GetProperty("seed").GetInt64(), secondMoves)!.Score;
        var flagged = await DataAsync(await SubmitAsync(token, secondId, "nhanh", score, secondMoves));
        Assert.Equal(("flagged", GameSessionService.ReasonTooFast), (flagged.GetProperty("status").GetString(), flagged.GetProperty("reason").GetString()));
    }

    [Fact]
    public async Task Bam_choi_nhieu_lan_cung_luc_chi_mo_mot_luot()
    {
        var (userId, token) = await MemberAsync(tickets: 1);

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => PostAsync(Start, token)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        await using var db = _fixture.CreateContext();
        Assert.Equal(1, await db.GameSessions.CountAsync(s => s.UserId == userId));
        Assert.Equal(0, await db.TicketLots.Where(l => l.UserId == userId).SumAsync(l => l.RemainingCount));
    }

    [Fact]
    public async Task Het_ve_dang_co_luot_mo_va_qua_gioi_han_ngay_thi_khong_mo_duoc()
    {
        var (_, empty) = await MemberAsync(tickets: 0);
        Assert.Equal(ErrorCodes.GameNoTickets, await ErrorCodeAsync(await PostAsync(Start, empty)));

        var (userId, token) = await MemberAsync(tickets: 3);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(Start, token)).StatusCode);
        Assert.Equal(ErrorCodes.GameSessionOpen, await ErrorCodeAsync(await PostAsync(Start, token)));

        // Thêm 19 lượt cho đủ 20 lượt hôm nay (mặc định game.playsPerDay)
        await using (var db = _fixture.CreateContext())
        {
            var now = DateTime.UtcNow;
            await db.GameSessions.Where(s => s.UserId == userId)
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.Status, GameSessionStatus.Accepted).SetProperty(s => s.StartedAtUtc, now.AddMinutes(-1)));
            for (var i = 0; i < 19; i++)
            {
                db.GameSessions.Add(new GameSession
                {
                    UserId = userId,
                    GameKey = SushiCatch.Key,
                    Seed = i,
                    Status = GameSessionStatus.Rejected,
                    StartedAtUtc = now.AddMinutes(-1),
                    ExpiresAtUtc = now.AddMinutes(1),
                });
            }

            await db.SaveChangesAsync();
        }

        Assert.Equal(ErrorCodes.GameDailyLimit, await ErrorCodeAsync(await PostAsync(Start, token)));
    }

    [Fact]
    public async Task Luot_qua_han_khong_nop_duoc_va_bi_dong()
    {
        var (userId, token) = await MemberAsync(tickets: 1);
        var id = (await DataAsync(await PostAsync(Start, token))).GetProperty("sessionId").GetGuid();
        await using (var db = _fixture.CreateContext())
        {
            await db.GameSessions.Where(s => s.Id == id).ExecuteUpdateAsync(u => u
                .SetProperty(s => s.StartedAtUtc, DateTime.UtcNow.AddMinutes(-5))
                .SetProperty(s => s.ExpiresAtUtc, DateTime.UtcNow.AddMinutes(-3)));
        }

        Assert.Equal(ErrorCodes.GameSessionExpired, await ErrorCodeAsync(await SubmitAsync(token, id, "tre", 0, [])));

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var job = scope.ServiceProvider.GetServices<IRecurringJob>().OfType<GameSessionExpiryJob>().Single();
            Assert.True(await job.RunAsync(CancellationToken.None) >= 1);
        }

        await using var check = _fixture.CreateContext();
        Assert.Equal(GameSessionStatus.Expired, (await check.GameSessions.SingleAsync(s => s.Id == id)).Status);
        Assert.Equal(0, await check.TicketLots.Where(l => l.UserId == userId).SumAsync(l => l.RemainingCount));
    }

    [Fact]
    public async Task Nop_thieu_khoa_hoac_thao_tac_sai_luat()
    {
        var (_, token) = await MemberAsync(tickets: 1);
        var id = (await DataAsync(await PostAsync(Start, token))).GetProperty("sessionId").GetGuid();

        Assert.Equal(ErrorCodes.ValidationFailed, await ErrorCodeAsync(await SubmitAsync(token, id, null, 0, [])));

        // Hai lần chuyển khay cùng một nhịp
        var result = await DataAsync(await SubmitAsync(token, id, "sai-luat", 0, [10, 1, 10, 2]));
        Assert.Equal(("rejected", GameSessionService.ReasonInvalidMoves), (result.GetProperty("status").GetString(), result.GetProperty("reason").GetString()));
    }

    // Seed ngẫu nhiên có thể hết mạng trước khi chạy hết chuỗi mẫu (thao tác sau lúc hết mạng là sai luật): khi đó nộp chuỗi rỗng
    private static int[] MovesFor(JsonElement session) =>
        SushiCatch.Replay((uint)session.GetProperty("seed").GetInt64(), Moves) is null ? [] : Moves;

    private async Task PlayedForAsync(Guid sessionId, TimeSpan duration)
    {
        await using var db = _fixture.CreateContext();
        var started = DateTime.UtcNow - duration;
        await db.GameSessions.Where(s => s.Id == sessionId).ExecuteUpdateAsync(u => u.SetProperty(s => s.StartedAtUtc, started));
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

    private async Task<(Guid Id, string Token)> MemberAsync(int tickets)
    {
        var email = AuthApiClient.NewEmail();
        var (token, _) = await new AuthApiClient(_http).RegisterAndLoginAsync(email);
        Guid id;
        await using (var db = _fixture.CreateContext())
        {
            id = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
            await db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsEmailVerified, true));
        }

        if (tickets > 0)
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            var ledger = scope.ServiceProvider.GetRequiredService<TicketLedger>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await unitOfWork.InTransactionAsync(async ct =>
            {
                await ledger.GrantAsync(id, TicketTransactionType.Admin, "TEST-" + id.ToString("N"), tickets, null, ct);
                await unitOfWork.SaveChangesAsync(ct);
                return true;
            }, CancellationToken.None);
        }

        return (id, token);
    }

    private Task<HttpResponseMessage> SubmitAsync(string token, Guid id, string? key, int score, int[] moves)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/games/sessions/{id}/submit") { Content = JsonContent.Create(new { score, moves }) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key);
        }

        return _http.SendAsync(request);
    }

    private Task<HttpResponseMessage> PostAsync(string path, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _http.SendAsync(request);
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
    }

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errorCode").GetString();
}
