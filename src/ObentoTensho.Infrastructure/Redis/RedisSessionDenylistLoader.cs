using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace ObentoTensho.Infrastructure.Redis;

// Nạp danh sách phiên bị thu hồi trước khi nhận request. Redis chậm hoặc lỗi thì sau 5 giây bỏ qua, API vẫn khởi động (PERF-43)
internal sealed partial class RedisSessionDenylistLoader(RedisSessionDenylist denylist, ILogger<RedisSessionDenylistLoader> logger) : IHostedService
{
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(5);

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Budget);
        try
        {
            // Task.Run: lần đầu dùng Redis là lúc kết nối, việc này chạy đồng bộ
            var loaded = await Task.Run(() => denylist.LoadAsync(timeout.Token), timeout.Token);
            LogLoaded(logger, loaded);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException
                                   || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogLoadFailed(logger, ex);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(Level = LogLevel.Information, Message = "Đã nạp {Count} phiên bị thu hồi từ Redis.")]
    private static partial void LogLoaded(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Không nạp được phiên bị thu hồi từ Redis; tiếp tục khởi động.")]
    private static partial void LogLoadFailed(ILogger logger, Exception exception);
}
