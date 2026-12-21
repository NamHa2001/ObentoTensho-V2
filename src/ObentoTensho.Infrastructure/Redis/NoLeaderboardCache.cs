using ObentoTensho.Core.Gaming.Abstractions;
using ObentoTensho.Core.Gaming.Domain;

namespace ObentoTensho.Infrastructure.Redis;

// Chưa cấu hình Redis: bảng xếp hạng luôn tính từ SQL
internal sealed class NoLeaderboardCache : ILeaderboardCache
{
    public Task RecordAsync(string key, Guid userId, double composite, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<LeaderboardSnapshot?> ReadAsync(string key, int top, Guid? userId, CancellationToken cancellationToken) =>
        Task.FromResult<LeaderboardSnapshot?>(null);

    public Task ReplaceAsync(string key, IReadOnlyList<LeaderboardStanding> standings, DateTime expiresAtUtc, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
