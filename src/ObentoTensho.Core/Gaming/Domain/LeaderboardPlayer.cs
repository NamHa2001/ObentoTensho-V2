namespace ObentoTensho.Core.Gaming.Domain;

// Thông tin công khai của người chơi trên bảng xếp hạng: chỉ biệt danh và ảnh đại diện, không lộ họ tên (SEC-21)
public sealed record LeaderboardPlayer(Guid UserId, string? Nickname, Guid? AvatarImageId, bool Visible);
