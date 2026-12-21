using System.Globalization;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Gaming.Abstractions;
using ObentoTensho.Core.Gaming.Domain;
using ObentoTensho.Core.Time;

namespace ObentoTensho.Core.Gaming.Services;

// Mọi thay đổi vé đi qua đây, trong transaction của bên gọi (BR-GAM-01): khóa hàng của khách, ghi sổ cái, cập nhật lô FIFO.
// Bất biến: số vé = Σ RemainingCount của các lô còn hạn, không bao giờ âm. Kiểm "đã ghi chưa" sau khi khóa nên hai
// request cùng lúc (bấm điểm danh hai lần) không đụng ràng buộc duy nhất.
public sealed class TicketLedger(ITicketRepository tickets, GameSettings settings, IClock clock)
{
    // BR-GAM-09: chỉ thành viên đã xác thực email, còn hoạt động mới nhận vé; quán tắt game thì không cấp vé mới (BR-GAM-15).
    // Trả số vé đã cấp (0 nếu đã cấp cho sự kiện này)
    public async Task<int> GrantAsync(Guid userId, TicketTransactionType type, string referenceId, int count, string? note, CancellationToken cancellationToken)
    {
        if (count <= 0
            || !settings.Enabled
            || await tickets.LockUserAsync(userId, cancellationToken) is not { IsDeleted: false, IsActive: true, IsEmailVerified: true }
            || await tickets.EntryExistsAsync(userId, type, referenceId, cancellationToken))
        {
            return 0;
        }

        var now = clock.UtcNow;
        var entry = Add(userId, count, type, referenceId, note, now);
        tickets.AddLot(new TicketLot { Entry = entry, UserId = userId, RemainingCount = count, ExpiresAtUtc = now.AddDays(settings.ValidityDays) });
        return count;
    }

    // Trừ vé khi bắt đầu lượt chơi, lô sắp hết hạn trước (FIFO). Trả false nếu không đủ vé hoặc đã trừ cho mã này
    public async Task<bool> SpendAsync(Guid userId, string referenceId, int count, CancellationToken cancellationToken)
    {
        if (count <= 0
            || await tickets.LockUserAsync(userId, cancellationToken) is null
            || await tickets.EntryExistsAsync(userId, TicketTransactionType.Spend, referenceId, cancellationToken))
        {
            return false;
        }

        var now = clock.UtcNow;
        var lots = await tickets.ListUsableLotsAsync(userId, now, cancellationToken);
        if (lots.Sum(l => l.RemainingCount) < count)
        {
            return false;
        }

        var left = count;
        foreach (var lot in lots)
        {
            var take = Math.Min(left, lot.RemainingCount);
            lot.RemainingCount -= take;
            left -= take;
            if (left == 0)
            {
                break;
            }
        }

        Add(userId, -count, TicketTransactionType.Spend, referenceId, note: null, now);
        return true;
    }

    // Đơn bị hủy sau khi đã cấp vé: thu hồi phần vé của lần cấp đó chưa dùng; phần đã dùng không truy thu (docs/srs/21 §6)
    public async Task<int> RevokeUnusedAsync(Guid userId, TicketTransactionType grantType, string referenceId, CancellationToken cancellationToken)
    {
        if (await tickets.LockUserAsync(userId, cancellationToken) is null
            || await tickets.FindEntryAsync(userId, grantType, referenceId, cancellationToken) is not { Delta: > 0 } granted
            || await tickets.EntryExistsAsync(userId, TicketTransactionType.Revoke, referenceId, cancellationToken)
            || await tickets.FindLotAsync(granted.Id, cancellationToken) is not { RemainingCount: > 0 } lot)
        {
            return 0;
        }

        var take = lot.RemainingCount;
        lot.RemainingCount = 0;
        Add(userId, -take, TicketTransactionType.Revoke, referenceId, $"Thu hồi {take}/{granted.Delta} vé", clock.UtcNow);
        return take;
    }

    // Ghi "hết hạn" cho phần còn lại của các lô quá hạn. Trả số vé đã hết hạn
    public async Task<int> ExpireAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await tickets.LockUserAsync(userId, cancellationToken) is null)
        {
            return 0;
        }

        var now = clock.UtcNow;
        var expired = await tickets.ListExpiredLotsAsync(userId, now, cancellationToken);
        var count = expired.Sum(l => l.RemainingCount);
        if (count == 0)
        {
            return 0;
        }

        foreach (var lot in expired)
        {
            lot.RemainingCount = 0;
        }

        var reference = now.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
        Add(userId, -count, TicketTransactionType.Expired, reference, $"Hết hạn {expired.Count} lô vé", now);
        return count;
    }

    private TicketEntry Add(Guid userId, int delta, TicketTransactionType type, string referenceId, string? note, DateTime now)
    {
        var entry = new TicketEntry
        {
            UserId = userId,
            Delta = delta,
            Type = type,
            ReferenceId = referenceId,
            Note = note,
            CreatedAtUtc = now,
        };
        tickets.AddEntry(entry);
        return entry;
    }
}
