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

    public async Task<IReadOnlyList<(Guid UserId, int Score, DateTime AchievedAtUtc)>> BestScoresAsync(string gameKey, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
    {
        // Lượt nộp trong mùa của người chơi còn hoạt động (BR-GAM-09)
        var accepted = db.GameSessions.Where(s => s.GameKey == gameKey && s.Status == GameSessionStatus.Accepted
            && s.SubmittedAtUtc >= fromUtc && s.SubmittedAtUtc < toUtc
            && db.Users.Any(u => u.Id == s.UserId && u.IsActive && !u.IsDeleted));
        var best = accepted.GroupBy(s => s.UserId).Select(g => new { UserId = g.Key, Score = g.Max(s => s.Score) });
        var rows = await accepted
            .Join(best, s => new { s.UserId, s.Score }, b => new { b.UserId, b.Score }, (s, _) => s)
            .GroupBy(s => new { s.UserId, s.Score })
            .Select(g => new { g.Key.UserId, g.Key.Score, At = g.Min(s => s.SubmittedAtUtc) })
            .ToListAsync(cancellationToken);
        return rows.Select(r => (r.UserId, r.Score!.Value, r.At!.Value)).ToList();
    }

    public async Task<IReadOnlyList<LeaderboardPlayer>> PlayersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
            .Select(u => new LeaderboardPlayer(u.Id, u.Nickname, u.AvatarImageId, u.IsActive && !u.IsDeleted))
            .ToListAsync(cancellationToken);

    public Task<Guid?> OwnerAsync(Guid id, CancellationToken cancellationToken) =>
        db.GameSessions.AsNoTracking().Where(s => s.Id == id).Select(s => (Guid?)s.UserId).SingleOrDefaultAsync(cancellationToken);

    public async Task<(IReadOnlyList<GameSession> Items, int Total)> ListAsync(GameSessionStatus status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.GameSessions.AsNoTracking().Where(s => s.Status == status);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(s => s.SubmittedAtUtc).ThenByDescending(s => s.StartedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyDictionary<Guid, (string FullName, string? Nickname)>> UserNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName, u.Nickname })
            .ToDictionaryAsync(u => u.Id, u => (u.FullName, u.Nickname), cancellationToken);

    public Task<int> ExpireOpenAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        db.GameSessions.Where(s => s.Status == GameSessionStatus.Started && s.ExpiresAtUtc <= nowUtc)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.Status, GameSessionStatus.Expired), cancellationToken);
}
