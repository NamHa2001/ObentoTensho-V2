using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using ObentoTensho.Core.Auth.Abstractions;

namespace ObentoTensho.Infrastructure.Security;

// Trong bộ nhớ tiến trình như các bộ đếm khác; khi bật Redis thì RedisSessionDenylist ghi thêm vào Redis
internal sealed class MemorySessionDenylist(IMemoryCache cache, IOptions<JwtOptions> options) : ISessionDenylist
{
    public TimeSpan Lifetime => TimeSpan.FromMinutes(options.Value.AccessTokenMinutes) + JwtOptions.ClockSkew + TimeSpan.FromMinutes(1);

    public void RevokeSession(Guid sessionId) => RevokeSession(sessionId, Lifetime);

    // Nạp lại từ Redis sau khi khởi động: chỉ nhớ phần thời gian còn lại
    public void RevokeSession(Guid sessionId, TimeSpan remaining) => cache.Set(Key(sessionId), true, remaining);

    public bool IsRevoked(Guid sessionId) => cache.TryGetValue(Key(sessionId), out _);

    private static string Key(Guid id) => "denylist:session:" + id.ToString("N");
}
