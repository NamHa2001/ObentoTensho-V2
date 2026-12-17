using Microsoft.Extensions.Options;
using StackExchange.Redis;
using StackExchange.Redis.KeyspaceIsolation;

namespace ObentoTensho.Infrastructure.Redis;

// PERF-42: một ConnectionMultiplexer cho cả tiến trình, kết nối khi dùng lần đầu, mất kết nối thì thư viện tự nối lại.
// Redis chưa lên lúc khởi động thì API vẫn chạy; lệnh Redis báo lỗi để nơi gọi lùi về bộ nhớ (PERF-43)
public sealed class RedisStore : IDisposable
{
    // Mặc định theo PERF-42; chuỗi kết nối ghi đè được (máy dev ở xa Redis đặt syncTimeout/asyncTimeout lớn hơn)
    private const string Defaults = "connectTimeout=3000,syncTimeout=250,asyncTimeout=250,";

    private readonly RedisOptions _options;
    private readonly Lazy<ConnectionMultiplexer>? _connection;

    public RedisStore(IOptions<RedisOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        if (_options.Enabled)
        {
            _connection = new Lazy<ConnectionMultiplexer>(Connect, LazyThreadSafetyMode.ExecutionAndPublication);
        }
    }

    public bool Enabled => _connection is not null;

    // null khi chưa bật Redis; mọi khóa tự mang KeyPrefix
    public IDatabase? Database => _connection?.Value.GetDatabase().WithKeyPrefix(_options.KeyPrefix);

    // Tắt máy thì gửi nốt các lệnh không chờ trả lời (vd phiên vừa bị thu hồi) rồi mới đóng
    public void Dispose()
    {
        if (_connection is { IsValueCreated: true })
        {
            _connection.Value.Close(allowCommandsToComplete: true);
            _connection.Value.Dispose();
        }
    }

    private ConnectionMultiplexer Connect()
    {
        var config = ConfigurationOptions.Parse(Defaults + _options.ConnectionString);
        config.AbortOnConnectFail = false;
        config.ClientName = "obento-api";
        return ConnectionMultiplexer.Connect(config);
    }
}
