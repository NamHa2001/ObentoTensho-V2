namespace ObentoTensho.Core.Gaming.Domain;

// Một dòng bảng xếp hạng: Rank tính từ 1
public sealed record LeaderboardStanding(int Rank, Guid UserId, double Composite);
