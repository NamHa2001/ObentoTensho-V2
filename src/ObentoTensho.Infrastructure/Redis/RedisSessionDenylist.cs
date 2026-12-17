using Microsoft.Extensions.Logging;
using ObentoTensho.Core.Auth.Abstractions;
using ObentoTensho.Infrastructure.Security;
using StackExchange.Redis;

namespace ObentoTensho.Infrastructure.Redis;

// SEC-50 khi bật Redis: kiểm tra vẫn đọc bộ nhớ (mỗi request không tốn lệnh Redis), mỗi lần thu hồi ghi thêm vào một ZSET
// với điểm là lúc hết hạn. Khởi động lại (IIS tái chế, deploy) thì nạp lại, nên access token của phiên đã đăng xuất không
// dùng lại được. Redis lỗi thì vẫn chặn được trong tiến trình đang chạy như khi chưa có Redis
internal sealed partial class RedisSessionDenylist(
    MemorySessionDenylist local,
    RedisStore redis,
    TimeProvider time,
    ILogger<RedisSessionDenylist> logger) : ISessionDenylist
{
    internal const string Key = "denylist:sessions";

    public TimeSpan Lifetime => local.Lifetime;

    public bool IsRevoked(Guid sessionId) => local.IsRevoked(sessionId);

    public void RevokeSession(Guid sessionId)
    {
        local.RevokeSession(sessionId);
        var now = time.GetUtcNow();
        try
        {
            // Không chờ Redis trả lời: đăng xuất không chậm thêm, Redis lỗi cũng không làm hỏng đăng xuất
            var db = redis.Database!;
            db.SortedSetAdd(Key, sessionId.ToString("N"), (now + Lifetime).ToUnixTimeSeconds(), CommandFlags.FireAndForget);
            db.SortedSetRemoveRangeByScore(Key, double.NegativeInfinity, now.ToUnixTimeSeconds(), flags: CommandFlags.FireAndForget);
            db.KeyExpire(Key, Lifetime, CommandFlags.FireAndForget);
        }
        catch (RedisException ex)
        {
            LogWriteFailed(logger, ex);
        }
    }

    // Trả về số phiên còn hạn đã nạp
    public async Task<int> LoadAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().ToUnixTimeSeconds();
        var entries = await redis.Database!
            .SortedSetRangeByScoreWithScoresAsync(Key, now, double.PositiveInfinity, Exclude.Start)
            .WaitAsync(cancellationToken);

        var loaded = 0;
        foreach (var entry in entries)
        {
            if (Guid.TryParseExact(entry.Element.ToString(), "N", out var sessionId))
            {
                local.RevokeSession(sessionId, TimeSpan.FromSeconds(entry.Score - now));
                loaded++;
            }
        }

        return loaded;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Không ghi được phiên bị thu hồi vào Redis; chỉ chặn trong tiến trình hiện tại.")]
    private static partial void LogWriteFailed(ILogger logger, Exception exception);
}
