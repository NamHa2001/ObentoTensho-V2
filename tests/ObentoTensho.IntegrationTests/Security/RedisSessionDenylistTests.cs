using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ObentoTensho.IntegrationTests.Auth;
using ObentoTensho.IntegrationTests.Fixtures;

namespace ObentoTensho.IntegrationTests.Security;

// SEC-50 khi bật Redis: phiên đã đăng xuất vẫn bị chặn sau khi API khởi động lại (IIS tái chế, deploy).
// PERF-43: Redis không gọi được thì đăng nhập/đăng xuất vẫn chạy, /health/ready báo Degraded.
// Khóa Redis của test tự hết hạn theo đời access token nên không cần dọn
[Collection(SqlServerFixture.CollectionName)]
public sealed class RedisSessionDenylistTests(SqlServerFixture fixture)
{
    [Fact]
    public async Task Phien_da_dang_xuat_van_bi_chan_sau_khi_api_khoi_dong_lai()
    {
        // Hai lần chạy dùng chung khóa ký JWT và tiền tố Redis, như cùng một host khởi động lại
        var settings = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Jwt:SigningKeys:test-1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["Redis:ConnectionString"] = TestRedis.ConnectionString,
            ["Redis:KeyPrefix"] = TestRedis.NewKeyPrefix(),
        };
        var email = AuthApiClient.NewEmail();
        string revoked;
        string other;

        using (var before = new ApiFactory(fixture.ConnectionString, settings))
        using (var http = before.CreateApiClient())
        {
            var api = new AuthApiClient(http);
            (revoked, var refresh) = await api.RegisterAndLoginAsync(email);
            other = await AuthApiClient.ReadAccessTokenAsync(await api.LoginAsync(email));
            Assert.True((await api.LogoutAsync(refresh)).IsSuccessStatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await api.GetProtectedAsync(revoked)).StatusCode);
            Assert.Equal(HealthStatus.Healthy, await RedisHealthAsync(before));
        }

        using var after = new ApiFactory(fixture.ConnectionString, settings);
        using var httpAfter = after.CreateApiClient();
        var apiAfter = new AuthApiClient(httpAfter);
        Assert.Equal(HttpStatusCode.Unauthorized, (await apiAfter.GetProtectedAsync(revoked)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await apiAfter.GetProtectedAsync(other)).StatusCode);
    }

    [Fact]
    public async Task Redis_khong_goi_duoc_thi_dang_nhap_dang_xuat_van_chay()
    {
        var settings = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Cổng 1 không có gì lắng nghe
            ["Redis:ConnectionString"] = "127.0.0.1:1,connectTimeout=300,syncTimeout=300,asyncTimeout=300",
            ["Redis:KeyPrefix"] = "test:",
        };
        using var factory = new ApiFactory(fixture.ConnectionString, settings);
        using var http = factory.CreateApiClient();
        var api = new AuthApiClient(http);

        var (access, refresh) = await api.RegisterAndLoginAsync(AuthApiClient.NewEmail());
        Assert.Equal(HttpStatusCode.OK, (await api.GetProtectedAsync(access)).StatusCode);
        Assert.True((await api.LogoutAsync(refresh)).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.GetProtectedAsync(access)).StatusCode);

        Assert.Equal(HealthStatus.Degraded, await RedisHealthAsync(factory));
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/health/ready")).StatusCode);
    }

    private static async Task<HealthStatus> RedisHealthAsync(ApiFactory factory)
    {
        var report = await factory.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync(c => string.Equals(c.Name, "redis", StringComparison.Ordinal));
        return report.Entries["redis"].Status;
    }
}
