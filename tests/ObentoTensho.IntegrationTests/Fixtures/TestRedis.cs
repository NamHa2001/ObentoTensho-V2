namespace ObentoTensho.IntegrationTests.Fixtures;

// Test cần Redis thật: CI chạy Valkey và đặt OBENTO_TEST_REDIS; máy dev tự đặt biến này (vd tới Upstash dùng chung,
// mỗi test một tiền tố khóa riêng nên không đụng dữ liệu của môi trường khác)
public static class TestRedis
{
    private const string ConnectionVariable = "OBENTO_TEST_REDIS";

    public static string ConnectionString =>
        Environment.GetEnvironmentVariable(ConnectionVariable) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Test này cần Redis: đặt biến {ConnectionVariable} (CI tự đặt).");

    public static string NewKeyPrefix() => "t" + Guid.NewGuid().ToString("N")[..12] + ":";
}
