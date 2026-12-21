using Microsoft.EntityFrameworkCore;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Gaming.Abstractions;
using ObentoTensho.Core.Gaming.Domain;

namespace ObentoTensho.Infrastructure.Persistence.Repositories;

internal sealed class GameSessionRepository(AppDbContext db) : IGameSessionRepository
{
    public void Add(GameSession session) => db.GameSessions.Add(session);

    public Task<GameSession?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.GameSessions.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<GameSession?> FindOpenAsync(Guid userId, string gameKey, CancellationToken cancellationToken) =>
        db.GameSessions.SingleOrDefaultAsync(s => s.UserId == userId && s.GameKey == gameKey && s.Status == GameSessionStatus.Started, cancellationToken);

    public Task<int> CountStartedSinceAsync(Guid userId, string gameKey, DateTime sinceUtc, CancellationToken cancellationToken) =>
        db.GameSessions.CountAsync(s => s.UserId == userId && s.GameKey == gameKey && s.StartedAtUtc >= sinceUtc, cancellationToken);

    public Task<DateTime?> LastStartedAtAsync(Guid userId, string gameKey, CancellationToken cancellationToken) =>
        db.GameSessions.Where(s => s.UserId == userId && s.GameKey == gameKey).MaxAsync(s => (DateTime?)s.StartedAtUtc, cancellationToken);

    public Task<int> ExpireOpenAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        db.GameSessions.Where(s => s.Status == GameSessionStatus.Started && s.ExpiresAtUtc <= nowUtc)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.Status, GameSessionStatus.Expired), cancellationToken);
}
