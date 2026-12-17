using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace ObentoTensho.Infrastructure.Redis;

// PERF-43: Redis lỗi chỉ là Degraded, vì đặt bàn, đặt món, đăng nhập vẫn chạy không cần Redis
public sealed class RedisHealthCheck(RedisStore redis) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!redis.Enabled)
        {
            return HealthCheckResult.Healthy("Chưa bật Redis.");
        }

        try
        {
            var latency = await redis.Database!.PingAsync().WaitAsync(cancellationToken);
            return HealthCheckResult.Healthy($"Redis trả lời sau {latency.TotalMilliseconds:0} ms.");
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            return HealthCheckResult.Degraded("Không gọi được Redis.", ex);
        }
    }
}
