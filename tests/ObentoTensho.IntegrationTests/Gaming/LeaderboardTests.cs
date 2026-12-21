using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Gaming.Domain;
using ObentoTensho.Core.Gaming.Services;
using ObentoTensho.Core.Settings.Domain;
using ObentoTensho.Core.Settings.Services;
using ObentoTensho.IntegrationTests.Auth;
using ObentoTensho.IntegrationTests.Fixtures;

namespace ObentoTensho.IntegrationTests.Gaming;

// docs/srs/21 §5.3, §8, §14: điểm cao nhất trong mùa của mỗi người, bằng điểm ai đạt sớm hơn xếp trên; chỉ hiện biệt danh;
// tài khoản bị khóa không hiện; có Redis thì kết quả giống hệt khi tính từ SQL (lần đầu dựng từ SQL, sau đó ghi thêm điểm mới).
// Điểm thử rất cao (≥ 9.000.000) để luôn đứng đầu, không phụ thuộc lượt chơi của các test khác trong cùng CSDL
[Collection(SqlServerFixture.CollectionName)]
public sealed class LeaderboardTests(SqlServerFixture fixture) : IAsyncLifetime
{
    private const string Path = "/api/v1/games/" + SushiCatch.Key + "/leaderboard";

    public Task InitializeAsync() => SetGameEnabledAsync(true);

    public Task DisposeAsync() => SetGameEnabledAsync(false);

    [Fact]
    public async Task Xep_theo_diem_cao_nhat_bang_diem_ai_som_hon_xep_tren()
    {
        using var factory = new ApiFactory(fixture.ConnectionString);
        using var http = factory.CreateApiClient();
        var players = await SeedAsync(factory, http);

        var board = await GetAsync(http, players.A.Token);

        var top = board.GetProperty("top").EnumerateArray().Take(3).ToList();
        Assert.Equal(["B" + players.Tag, "A" + players.Tag, "C" + players.Tag], top.Select(e => e.GetProperty("nickname").GetString()), StringComparer.Ordinal);
        Assert.Equal([9_000_500, 9_000_500, 9_000_100], top.Select(e => e.GetProperty("score").GetInt32()));
        Assert.Equal([1, 2, 3], top.Select(e => e.GetProperty("rank").GetInt32()));
        Assert.True(top[1].GetProperty("isMe").GetBoolean());
        Assert.Equal((2, 9_000_500), (board.GetProperty("me").GetProperty("rank").GetInt32(), board.GetProperty("me").GetProperty("score").GetInt32()));

        // Người chơi bị khóa không hiện (BR-GAM-09); khách vãng lai xem được, không có "me"
        Assert.DoesNotContain(board.GetProperty("top").EnumerateArray(), e => string.Equals(e.GetProperty("nickname").GetString(), "D" + players.Tag, StringComparison.Ordinal));
        var anonymous = await GetAsync(http, token: null);
        Assert.Equal(JsonValueKind.Null, anonymous.GetProperty("me").ValueKind);
        Assert.Equal("week", anonymous.GetProperty("period").GetString());
    }

    [Fact]
    public async Task Mua_truoc_rong_mua_sai_bao_loi_tat_game_bao_dong()
    {
        using var factory = new ApiFactory(fixture.ConnectionString);
        using var http = factory.CreateApiClient();

        var previous = await GetAsync(http, null, "?season=previous");
        Assert.DoesNotContain(previous.GetProperty("top").EnumerateArray(), e => e.GetProperty("score").GetInt32() >= 9_000_000);

        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync(Path + "?season=last")).StatusCode);

        await SetGameEnabledAsync(false);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SettingsSeeder>().RefreshAsync(CancellationToken.None);
        }

        var disabled = await http.GetAsync(Path);
        Assert.Equal(ErrorCodes.GameDisabled, (await disabled.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Co_redis_ket_qua_giong_sql_va_nhan_diem_moi()
    {
        // Hai API dùng chung khóa ký JWT để token của người chơi dùng được ở cả hai
        var signing = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Jwt:SigningKeys:test-1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        };
        var settings = new Dictionary<string, string>(signing, StringComparer.Ordinal)
        {
            ["Redis:ConnectionString"] = TestRedis.ConnectionString,
            ["Redis:KeyPrefix"] = TestRedis.NewKeyPrefix(),
        };
        using var sqlOnly = new ApiFactory(fixture.ConnectionString, signing);
        using var sqlHttp = sqlOnly.CreateApiClient();
        using var withRedis = new ApiFactory(fixture.ConnectionString, settings);
        using var redisHttp = withRedis.CreateApiClient();
        var players = await SeedAsync(sqlOnly, sqlHttp);

        // Lần đầu dựng từ SQL, lần sau đọc Redis
        var first = await GetAsync(redisHttp, players.A.Token);
        var cached = await GetAsync(redisHttp, players.A.Token);
        var fromSql = await GetAsync(sqlHttp, players.A.Token);
        Assert.Equal(Ranking(fromSql), Ranking(first));
        Assert.Equal(Ranking(fromSql), Ranking(cached));
        Assert.Equal(fromSql.GetProperty("me").GetProperty("rank").GetInt32(), cached.GetProperty("me").GetProperty("rank").GetInt32());

        // Điểm mới ghi thẳng vào Redis khi nộp: C vượt lên đầu
        await using (var scope = withRedis.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<GameLeaderboardService>().RecordAsync(SushiCatch.Key, players.C.Id, 9_000_900, DateTime.UtcNow, CancellationToken.None);
        }

        Assert.Equal("C" + players.Tag, (await GetAsync(redisHttp, null)).GetProperty("top")[0].GetProperty("nickname").GetString());
    }

    private static List<string> Ranking(JsonElement board) =>
        board.GetProperty("top").EnumerateArray().Select(e => $"{e.GetProperty("rank").GetInt32()}:{e.GetProperty("nickname").GetString()}:{e.GetProperty("score").GetInt32()}").ToList();

    private async Task<Seeded> SeedAsync(ApiFactory factory, HttpClient http)
    {
        // Xóa điểm thử của lần chạy trước để ba người mới đứng đầu
        await using (var db = fixture.CreateContext())
        {
            await db.GameSessions.Where(s => s.Score >= 9_000_000).ExecuteUpdateAsync(u => u.SetProperty(s => s.Status, GameSessionStatus.Rejected));
        }

        var tag = Guid.NewGuid().ToString("N")[..6];
        var a = await MemberAsync(http, "A" + tag);
        var b = await MemberAsync(http, "B" + tag);
        var c = await MemberAsync(http, "C" + tag);
        var d = await MemberAsync(http, "D" + tag);
        var now = DateTime.UtcNow;
        await using (var db = fixture.CreateContext())
        {
            // A và B cùng 9.000.500 nhưng B đạt sớm hơn; A còn một lượt thấp hơn đạt sớm hơn nữa (không tính)
            Add(db, a.Id, 9_000_200, now.AddSeconds(-30));
            Add(db, b.Id, 9_000_500, now.AddSeconds(-20));
            Add(db, a.Id, 9_000_500, now.AddSeconds(-10));
            Add(db, c.Id, 9_000_100, now.AddSeconds(-5));
            Add(db, d.Id, 9_000_999, now.AddSeconds(-5));
            await db.SaveChangesAsync();
            await db.Users.Where(u => u.Id == d.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));
        }

        return new Seeded(tag, a, b, c);
    }

    private static void Add(Infrastructure.Persistence.AppDbContext db, Guid userId, int score, DateTime at) =>
        db.GameSessions.Add(new GameSession
        {
            UserId = userId,
            GameKey = SushiCatch.Key,
            Seed = 1,
            Status = GameSessionStatus.Accepted,
            StartedAtUtc = at.AddMinutes(-1),
            ExpiresAtUtc = at.AddMinutes(1),
            SubmittedAtUtc = at,
            ClaimedScore = score,
            Score = score,
        });

    private async Task<Member> MemberAsync(HttpClient http, string nickname)
    {
        var email = AuthApiClient.NewEmail();
        var (token, _) = await new AuthApiClient(http).RegisterAndLoginAsync(email);
        await using var db = fixture.CreateContext();
        var id = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        await db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Nickname, nickname));
        return new Member(id, token);
    }

    private static async Task<JsonElement> GetAsync(HttpClient http, string? token, string query = "")
    {
        var request = new HttpRequestMessage(HttpMethod.Get, Path + query);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var response = await http.SendAsync(request);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
    }

    private async Task SetGameEnabledAsync(bool enabled)
    {
        using var factory = new ApiFactory(fixture.ConnectionString);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SettingsSeeder>().RefreshAsync(CancellationToken.None);
        }

        await using var db = fixture.CreateContext();
        await db.SystemSettings.Where(s => s.Key == SettingKeys.GameEnabled).ExecuteUpdateAsync(s => s.SetProperty(x => x.Value, enabled ? "true" : "false"));
    }

    private sealed record Member(Guid Id, string Token);

    private sealed record Seeded(string Tag, Member A, Member B, Member C);
}
