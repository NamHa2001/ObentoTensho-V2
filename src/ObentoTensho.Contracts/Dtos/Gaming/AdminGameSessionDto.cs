using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Contracts.Dtos.Gaming;

/// <summary>Một ván trong hàng đợi duyệt của quán. <c>Seconds</c> là thời gian thực từ lúc mở lượt tới lúc nộp.</summary>
public sealed record AdminGameSessionDto(
    Guid Id,
    Guid UserId,
    string? CustomerName,
    string? Nickname,
    GameSessionStatus Status,
    int? Score,
    int? ClaimedScore,
    int? Ticks,
    string? Reason,
    DateTime StartedAtUtc,
    DateTime? SubmittedAtUtc,
    double? Seconds);
