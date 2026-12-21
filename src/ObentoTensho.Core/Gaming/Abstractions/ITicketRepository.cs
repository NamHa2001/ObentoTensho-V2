using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Auth.Domain;
using ObentoTensho.Core.Gaming.Domain;

namespace ObentoTensho.Core.Gaming.Abstractions;

public interface ITicketRepository
{
    // Khóa hàng Users (UPDLOCK) trong transaction hiện tại rồi trả bản được theo dõi: mọi thao tác vé của một khách chạy tuần tự
    Task<User?> LockUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<User?> FindUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<bool> EntryExistsAsync(Guid userId, TicketTransactionType type, string referenceId, CancellationToken cancellationToken);

    Task<TicketEntry?> FindEntryAsync(Guid userId, TicketTransactionType type, string referenceId, CancellationToken cancellationToken);

    void AddEntry(TicketEntry entry);

    void AddLot(TicketLot lot);

    // Lô của một lần nhận vé (bản được theo dõi để trừ)
    Task<TicketLot?> FindLotAsync(long ledgerId, CancellationToken cancellationToken);

    // Lô còn hạn còn vé của khách, hạn gần nhất trước (bản được theo dõi để trừ)
    Task<IReadOnlyList<TicketLot>> ListUsableLotsAsync(Guid userId, DateTime nowUtc, CancellationToken cancellationToken);

    // Số vé còn dùng được: tổng phần còn lại của các lô chưa hết hạn
    Task<int> BalanceAsync(Guid userId, DateTime nowUtc, CancellationToken cancellationToken);

    // Vé còn hạn nhưng hết hạn trước mốc (để nhắc khách)
    Task<(int Tickets, DateTime? NextExpiryUtc)> ExpiringAsync(Guid userId, DateTime nowUtc, DateTime untilUtc, CancellationToken cancellationToken);

    Task<(IReadOnlyList<TicketEntry> Items, int Total)> ListEntriesAsync(Guid userId, int page, int pageSize, CancellationToken cancellationToken);

    // Cho việc định kỳ: khách có lô đã hết hạn mà còn vé
    Task<IReadOnlyList<Guid>> UsersWithExpiredLotsAsync(DateTime nowUtc, int limit, CancellationToken cancellationToken);

    // Lô đã hết hạn mà còn vé của khách (bản được theo dõi)
    Task<IReadOnlyList<TicketLot>> ListExpiredLotsAsync(Guid userId, DateTime nowUtc, CancellationToken cancellationToken);

    // So khớp theo collation của cột (không phân biệt hoa thường)
    Task<bool> NicknameTakenAsync(string nickname, Guid exceptUserId, CancellationToken cancellationToken);
}
