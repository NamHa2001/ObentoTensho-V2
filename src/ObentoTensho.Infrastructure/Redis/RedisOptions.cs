using System.Text.RegularExpressions;

namespace ObentoTensho.Infrastructure.Redis;

// docs/srs/04 §6: Redis không bắt buộc; để trống ConnectionString thì mọi thứ chạy trong bộ nhớ tiến trình như trước.
// Máy dev và host thử dùng chung một CSDL Upstash nên mọi khóa mang KeyPrefix theo môi trường (PERF-46)
public sealed partial class RedisOptions
{
    public const string SectionName = "Redis";

    public string? ConnectionString { get; set; }

    // Vd "dev:", "host:"; chữ thường, số, gạch ngang, kết thúc bằng dấu hai chấm
    public string KeyPrefix { get; set; } = string.Empty;

    public bool Enabled => !string.IsNullOrWhiteSpace(ConnectionString);

    public static bool IsValidKeyPrefix(string? prefix) => prefix is not null && KeyPrefixPattern().IsMatch(prefix);

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,31}:$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex KeyPrefixPattern();
}
