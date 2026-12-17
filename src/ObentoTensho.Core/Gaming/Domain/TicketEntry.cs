using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Core.Gaming.Domain;

// Bảng TicketLedger — sổ cái vé chơi, chỉ thêm (docs/srs/08 §9). Mỗi (khách, loại, mã tham chiếu) chỉ ghi một lần (BR-GAM-01).
public sealed class TicketEntry
{
    public long Id { get; private set; }

    public required Guid UserId { get; init; }

    public required int Delta { get; init; }

    public required TicketTransactionType Type { get; init; }

    public required string ReferenceId { get; init; }

    public string? Note { get; init; }

    public required DateTime CreatedAtUtc { get; init; }
}
