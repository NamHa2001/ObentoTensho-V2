using ObentoTensho.Contracts.Dtos.Media;

namespace ObentoTensho.Contracts.Dtos.Gaming;

/// <summary>Một dòng bảng xếp hạng: chỉ biệt danh và ảnh đại diện, không có họ tên. <c>Nickname</c> null khi khách chưa đặt biệt danh.</summary>
public sealed record LeaderboardEntryDto(int Rank, string? Nickname, ImageDto? Avatar, int Score, bool IsMe);
