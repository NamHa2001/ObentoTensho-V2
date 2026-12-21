namespace ObentoTensho.Contracts.Dtos.Gaming;

/// <summary>Quán tặng vé cho khách (docs/srs/21 §6 "Sự kiện/Admin"): tối đa 10 vé mỗi lần, bắt buộc lý do.</summary>
public sealed record GrantTicketsRequest(int Count, string? Reason);
