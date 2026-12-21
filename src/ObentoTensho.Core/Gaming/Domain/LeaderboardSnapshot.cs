namespace ObentoTensho.Core.Gaming.Domain;

// Top của mùa, tổng số người chơi và dòng của người đang xem (nếu có điểm)
public sealed record LeaderboardSnapshot(IReadOnlyList<LeaderboardStanding> Top, int Players, LeaderboardStanding? Me);
