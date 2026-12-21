using System.Globalization;
using ObentoTensho.Contracts.Dtos;
using ObentoTensho.Contracts.Dtos.Gaming;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Audit.Abstractions;
using ObentoTensho.Core.Audit.Domain;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Gaming.Abstractions;
using ObentoTensho.Core.Time;

namespace ObentoTensho.Core.Gaming.Services;

// docs/srs/21 §5.1: thành viên xem số vé, vé sắp hết hạn, lịch sử; điểm danh nhận vé mỗi ngày (giờ VN)
public sealed class TicketService(
    ITicketRepository tickets,
    TicketLedger ledger,
    GameSettings settings,
    IAuditTrail audit,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public const int MaxPageSize = 100;

    // docs/srs/21 §6 "Sự kiện/Admin": giới hạn mỗi lần quán tặng vé
    public const int MaxStaffGrant = 10;
    public const int MaxReasonLength = 200;
    private static readonly TimeSpan ExpiringWindow = TimeSpan.FromDays(7);

    public async Task<Result<TicketSummaryDto>> SummaryAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await tickets.FindUserAsync(userId, cancellationToken) is not { IsDeleted: false })
        {
            return Result.Failure<TicketSummaryDto>(ErrorCodes.NotFound);
        }

        var now = clock.UtcNow;
        var balance = await tickets.BalanceAsync(userId, now, cancellationToken);
        var (expiring, next) = await tickets.ExpiringAsync(userId, now, now + ExpiringWindow, cancellationToken);
        var claimed = await tickets.EntryExistsAsync(userId, TicketTransactionType.DailyLogin, TodayKey(), cancellationToken);
        return Result.Success(new TicketSummaryDto(settings.Enabled, balance, expiring, next, claimed));
    }

    public async Task<PagedResponse<TicketEntryDto>> HistoryAsync(Guid userId, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var (items, total) = await tickets.ListEntriesAsync(userId, page, pageSize, cancellationToken);
        var dtos = items.Select(e => new TicketEntryDto(e.Id, e.Delta, e.Type, e.ReferenceId, e.Note, e.CreatedAtUtc)).ToArray();
        return new PagedResponse<TicketEntryDto>(dtos, new PageMeta(page, pageSize, total));
    }

    // docs/srs/21 §6 "đăng nhập hằng ngày": khách bấm nhận ở trang game, mỗi ngày (giờ VN) một lần
    public async Task<Result<DailyTicketDto>> ClaimDailyAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!settings.Enabled)
        {
            return Result.Failure<DailyTicketDto>(ErrorCodes.GameDisabled);
        }

        if (await tickets.FindUserAsync(userId, cancellationToken) is not { IsDeleted: false } user)
        {
            return Result.Failure<DailyTicketDto>(ErrorCodes.NotFound);
        }

        if (!user.IsEmailVerified)
        {
            return Result.Failure<DailyTicketDto>(ErrorCodes.EmailNotVerified);
        }

        return await unitOfWork.InTransactionAsync(async ct =>
        {
            var granted = await ledger.GrantAsync(userId, TicketTransactionType.DailyLogin, TodayKey(), settings.DailyLoginTickets, note: null, ct);
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success(new DailyTicketDto(granted, await tickets.BalanceAsync(userId, clock.UtcNow, ct)));
        }, cancellationToken);
    }

    // Quán tặng vé cho một khách, có lý do và ghi audit. Mỗi lần tặng là một mã riêng (ReferenceId)
    public async Task<Result<TicketSummaryDto>> GrantByStaffAsync(Guid userId, GrantTicketsRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reason = request.Reason?.Trim();
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (request.Count is < 1 or > MaxStaffGrant)
        {
            errors["count"] = [FieldErrorCodes.OutOfRange];
        }

        if (string.IsNullOrEmpty(reason))
        {
            errors["reason"] = [FieldErrorCodes.Required];
        }
        else if (reason.Length > MaxReasonLength)
        {
            errors["reason"] = [FieldErrorCodes.TooLong];
        }

        if (errors.Count > 0)
        {
            return Result.Failure<TicketSummaryDto>(ErrorCodes.ValidationFailed, errors);
        }

        if (!settings.Enabled)
        {
            return Result.Failure<TicketSummaryDto>(ErrorCodes.GameDisabled);
        }

        return await unitOfWork.TryInTransactionAsync(async ct =>
        {
            if (await tickets.LockUserAsync(userId, ct) is not { IsDeleted: false } user)
            {
                return Result.Failure<TicketSummaryDto>(ErrorCodes.NotFound);
            }

            // BR-GAM-09: chỉ thành viên đã xác thực email, còn hoạt động mới nhận vé
            if (!user.IsEmailVerified || !user.IsActive)
            {
                return Result.Failure<TicketSummaryDto>(user.IsActive ? ErrorCodes.EmailNotVerified : ErrorCodes.AccountLocked);
            }

            var reference = Guid.CreateVersion7().ToString("N");
            await ledger.GrantAsync(userId, TicketTransactionType.Admin, reference, request.Count, reason, ct);
            audit.Record(new AuditEntry("tickets.granted", "user", userId.ToString("D", CultureInfo.InvariantCulture), After: new { request.Count, Reason = reason, Reference = reference }));
            await unitOfWork.SaveChangesAsync(ct);
            return await SummaryAsync(userId, ct);
        }, cancellationToken);
    }

    private string TodayKey() => clock.TodayLocal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
