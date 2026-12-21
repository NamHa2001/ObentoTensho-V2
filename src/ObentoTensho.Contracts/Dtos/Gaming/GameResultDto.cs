using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Contracts.Dtos.Gaming;

/// <summary>
/// Kết quả chấm: <c>Accepted</c> tính điểm; <c>Flagged</c> điểm khớp nhưng chờ duyệt, chưa xếp hạng;
/// <c>Rejected</c> phát lại không khớp. <c>Score</c> là điểm máy chủ tính (null nếu chuỗi thao tác sai luật).
/// </summary>
public sealed record GameResultDto(Guid SessionId, GameSessionStatus Status, int? Score, string? Reason, DateTime? SubmittedAtUtc);
