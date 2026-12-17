using ObentoTensho.Core.Common;
using ObentoTensho.Core.Gaming.Abstractions;
using ObentoTensho.Core.Time;

namespace ObentoTensho.Core.Gaming.Services;

// docs/srs/21 §6: vé hết hạn sau ValidityDays; mỗi giờ ghi "hết hạn" vào sổ cái. Số dư đã không tính lô quá hạn
// ngay từ lúc quá hạn, việc này chỉ để sổ cái khớp số dư. Mỗi khách một transaction để một lỗi không chặn cả lượt
public sealed class TicketExpiryJob(ITicketRepository tickets, TicketLedger ledger, IUnitOfWork unitOfWork, IClock clock) : IRecurringJob
{
    private const int BatchSize = 200;

    public string Name => "game.tickets.expire";

    public TimeSpan Interval => TimeSpan.FromHours(1);

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var total = 0;
        foreach (var userId in await tickets.UsersWithExpiredLotsAsync(clock.UtcNow, BatchSize, cancellationToken))
        {
            total += await unitOfWork.InTransactionAsync(async ct =>
            {
                var expired = await ledger.ExpireAsync(userId, ct);
                await unitOfWork.SaveChangesAsync(ct);
                return expired;
            }, cancellationToken);
        }

        return total;
    }
}
