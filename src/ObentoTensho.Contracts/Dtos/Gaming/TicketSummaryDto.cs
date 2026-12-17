namespace ObentoTensho.Contracts.Dtos.Gaming;

/// <summary>
/// Vé chơi của thành viên (docs/srs/21 §5.1). <c>GameEnabled</c>: quán đang bật mini game (game.enabled).
/// <c>ExpiringTickets</c>/<c>NextExpiryAtUtc</c>: vé hết hạn trong 7 ngày tới. <c>DailyClaimed</c>: hôm nay (giờ VN) đã nhận vé điểm danh.
/// </summary>
public sealed record TicketSummaryDto(
    bool GameEnabled,
    int Balance,
    int ExpiringTickets,
    DateTime? NextExpiryAtUtc,
    bool DailyClaimed);
