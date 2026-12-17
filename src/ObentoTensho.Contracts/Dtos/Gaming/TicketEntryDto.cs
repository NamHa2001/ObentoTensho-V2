using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Contracts.Dtos.Gaming;

/// <summary>Một dòng lịch sử vé: <c>Delta</c> dương là nhận, âm là dùng, hết hạn hoặc thu hồi.</summary>
public sealed record TicketEntryDto(long Id, int Delta, TicketTransactionType Type, string? ReferenceId, string? Note, DateTime CreatedAtUtc);
