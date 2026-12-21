namespace ObentoTensho.Contracts.Dtos.Gaming;

/// <summary>Bảng xếp hạng một mùa. <c>Me</c> có khi người xem đã đăng nhập và có điểm trong mùa.</summary>
public sealed record LeaderboardDto(
    string GameKey,
    string Period,
    string Season,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    int Players,
    IReadOnlyList<LeaderboardEntryDto> Top,
    LeaderboardEntryDto? Me);
