namespace ObentoTensho.Contracts.Dtos.Gaming;

/// <summary>Biệt danh công khai trên bảng xếp hạng (BR-GAM-10). <c>NextChangeAtUtc</c>: lúc sớm nhất được đổi lại; null là đổi được ngay.</summary>
public sealed record NicknameDto(string? Nickname, DateTime? NextChangeAtUtc);
