namespace ObentoTensho.Core.Gaming.Domain;

// BR-GAM-01: phần còn lại của mỗi lần nhận vé, dùng/hết hạn theo hạn sớm nhất trước (FIFO).
// Số dư vé = Σ RemainingCount của các lô còn hạn = Σ Delta của sổ cái trừ phần lô đã quá hạn chưa kịp ghi "hết hạn".
public sealed class TicketLot
{
    public long LedgerId { get; private set; }

    public required TicketEntry Entry { get; init; }

    public required Guid UserId { get; init; }

    public required int RemainingCount { get; set; }

    public required DateTime ExpiresAtUtc { get; init; }
}
