using Microsoft.EntityFrameworkCore;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Auth.Domain;
using ObentoTensho.Core.Gaming.Abstractions;
using ObentoTensho.Core.Gaming.Domain;

namespace ObentoTensho.Infrastructure.Persistence.Repositories;

internal sealed class TicketRepository(AppDbContext db) : ITicketRepository
{
    public async Task<User?> LockUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        // Giữ khóa cập nhật tới hết transaction: hai thao tác vé của cùng khách chạy nối tiếp nhau
        await db.Database.ExecuteSqlAsync($"SELECT [Id] FROM [Users] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {userId}", cancellationToken);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is not null && db.Entry(user).State == EntityState.Unchanged)
        {
            // Bản đã nạp trước khi khóa có thể cũ; bản đang có thay đổi trong transaction này thì giữ nguyên
            await db.Entry(user).ReloadAsync(cancellationToken);
        }

        return user;
    }

    public Task<User?> FindUserAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public Task<bool> EntryExistsAsync(Guid userId, TicketTransactionType type, string referenceId, CancellationToken cancellationToken) =>
        db.TicketLedger.AnyAsync(e => e.UserId == userId && e.Type == type && e.ReferenceId == referenceId, cancellationToken);

    public Task<TicketEntry?> FindEntryAsync(Guid userId, TicketTransactionType type, string referenceId, CancellationToken cancellationToken) =>
        db.TicketLedger.AsNoTracking().SingleOrDefaultAsync(e => e.UserId == userId && e.Type == type && e.ReferenceId == referenceId, cancellationToken);

    public void AddEntry(TicketEntry entry) => db.TicketLedger.Add(entry);

    public void AddLot(TicketLot lot) => db.TicketLots.Add(lot);

    public Task<TicketLot?> FindLotAsync(long ledgerId, CancellationToken cancellationToken) =>
        db.TicketLots.SingleOrDefaultAsync(l => l.LedgerId == ledgerId, cancellationToken);

    public async Task<IReadOnlyList<TicketLot>> ListUsableLotsAsync(Guid userId, DateTime nowUtc, CancellationToken cancellationToken) =>
        await db.TicketLots.Where(l => l.UserId == userId && l.RemainingCount > 0 && l.ExpiresAtUtc > nowUtc)
            .OrderBy(l => l.ExpiresAtUtc).ThenBy(l => l.LedgerId)
            .ToListAsync(cancellationToken);

    public async Task<int> BalanceAsync(Guid userId, DateTime nowUtc, CancellationToken cancellationToken) =>
        await db.TicketLots.Where(l => l.UserId == userId && l.RemainingCount > 0 && l.ExpiresAtUtc > nowUtc).SumAsync(l => l.RemainingCount, cancellationToken);

    public async Task<(int Tickets, DateTime? NextExpiryUtc)> ExpiringAsync(Guid userId, DateTime nowUtc, DateTime untilUtc, CancellationToken cancellationToken)
    {
        var lots = await db.TicketLots.AsNoTracking()
            .Where(l => l.UserId == userId && l.RemainingCount > 0 && l.ExpiresAtUtc > nowUtc && l.ExpiresAtUtc <= untilUtc)
            .Select(l => new { l.RemainingCount, l.ExpiresAtUtc })
            .ToListAsync(cancellationToken);
        return lots.Count == 0 ? (0, null) : (lots.Sum(l => l.RemainingCount), lots.Min(l => l.ExpiresAtUtc));
    }

    public async Task<(IReadOnlyList<TicketEntry> Items, int Total)> ListEntriesAsync(Guid userId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var source = db.TicketLedger.AsNoTracking().Where(e => e.UserId == userId);
        var total = await source.CountAsync(cancellationToken);
        var items = await source.OrderByDescending(e => e.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<Guid>> UsersWithExpiredLotsAsync(DateTime nowUtc, int limit, CancellationToken cancellationToken) =>
        await db.TicketLots.AsNoTracking()
            .Where(l => l.RemainingCount > 0 && l.ExpiresAtUtc <= nowUtc)
            .Select(l => l.UserId).Distinct().Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TicketLot>> ListExpiredLotsAsync(Guid userId, DateTime nowUtc, CancellationToken cancellationToken) =>
        await db.TicketLots.Where(l => l.UserId == userId && l.RemainingCount > 0 && l.ExpiresAtUtc <= nowUtc).ToListAsync(cancellationToken);

    public Task<bool> NicknameTakenAsync(string nickname, Guid exceptUserId, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.Nickname == nickname && u.Id != exceptUserId, cancellationToken);
}
