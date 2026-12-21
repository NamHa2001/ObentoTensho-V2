using Microsoft.Extensions.Logging;
using ObentoTensho.Core.Gaming.Abstractions;
using ObentoTensho.Core.Gaming.Domain;
using StackExchange.Redis;

namespace ObentoTensho.Infrastructure.Redis;

// docs/srs/21 §8: ZSET lb:{game}:{mùa} (member = mã khách, score = điểm tổng hợp) và khóa đánh dấu "{…}:ready" khi đã dựng đủ
// từ SQL. Chưa có khóa đánh dấu thì không ghi lẻ, để bảng không bao giờ chỉ có một phần người chơi. Redis lỗi thì báo
// "không có" cho nơi gọi đọc SQL (GAM-NFR-01)
internal sealed partial class RedisLeaderboardCache(RedisStore redis, ILogger<RedisLeaderboardCache> logger) : ILeaderboardCache
{
    // ZADD GT: chỉ thay khi điểm mới cao hơn (Redis 6.2+)
    private const string RecordScript = """
        if redis.call('EXISTS', KEYS[2]) == 0 then return -1 end
        return redis.call('ZADD', KEYS[1], 'GT', ARGV[1], ARGV[2])
        """;

    public async Task RecordAsync(string key, Guid userId, double composite, CancellationToken cancellationToken)
    {
        try
        {
            await redis.Database!.ScriptEvaluateAsync(RecordScript, [key, Ready(key)], [composite, LeaderboardScore.Member(userId)]).WaitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            // Bỏ khóa đánh dấu để lần đọc sau dựng lại từ SQL (đã gồm điểm này)
            LogFailed(logger, ex);
            await TryDeleteReadyAsync(key);
        }
    }

    public async Task<LeaderboardSnapshot?> ReadAsync(string key, int top, Guid? userId, CancellationToken cancellationToken)
    {
        try
        {
            var db = redis.Database!;
            if (!await db.KeyExistsAsync(Ready(key)).WaitAsync(cancellationToken))
            {
                return null;
            }

            var batch = db.CreateBatch();
            var range = batch.SortedSetRangeByRankWithScoresAsync(key, 0, top - 1, Order.Descending);
            var count = batch.SortedSetLengthAsync(key);
            var member = userId is { } id ? LeaderboardScore.Member(id) : null;
            var rank = member is null ? null : batch.SortedSetRankAsync(key, member, Order.Descending);
            var score = member is null ? null : batch.SortedSetScoreAsync(key, member);
            batch.Execute();

            var standings = (await range.WaitAsync(cancellationToken))
                .Select((e, i) => new LeaderboardStanding(i + 1, Guid.ParseExact(e.Element.ToString(), "N"), e.Score))
                .ToList();
            LeaderboardStanding? me = null;
            if (rank is not null && score is not null
                && await rank.WaitAsync(cancellationToken) is { } r
                && await score.WaitAsync(cancellationToken) is { } s)
            {
                me = new LeaderboardStanding((int)r + 1, userId!.Value, s);
            }

            return new LeaderboardSnapshot(standings, (int)await count.WaitAsync(cancellationToken), me);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            LogFailed(logger, ex);
            return null;
        }
    }

    public async Task ReplaceAsync(string key, IReadOnlyList<LeaderboardStanding> standings, DateTime expiresAtUtc, CancellationToken cancellationToken)
    {
        try
        {
            var tran = redis.Database!.CreateTransaction();
            _ = tran.KeyDeleteAsync(key);
            if (standings.Count > 0)
            {
                _ = tran.SortedSetAddAsync(key, standings.Select(s => new SortedSetEntry(LeaderboardScore.Member(s.UserId), s.Composite)).ToArray());
                _ = tran.KeyExpireAsync(key, expiresAtUtc);
            }

            _ = tran.StringSetAsync(Ready(key), "1");
            _ = tran.KeyExpireAsync(Ready(key), expiresAtUtc);
            await tran.ExecuteAsync().WaitAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            LogFailed(logger, ex);
        }
    }

    private static string Ready(string key) => key + ":ready";

    private async Task TryDeleteReadyAsync(string key)
    {
        try
        {
            await redis.Database!.KeyDeleteAsync(Ready(key));
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            LogFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Bảng xếp hạng trên Redis lỗi; đọc từ SQL.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
