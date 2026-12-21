namespace ObentoTensho.Contracts.Dtos.Gaming;

/// <summary>Lượt chơi vừa mở: client chạy game theo <c>Seed</c> (số 32 bit không dấu), nộp điểm trước <c>ExpiresAtUtc</c>.</summary>
public sealed record GameSessionDto(Guid SessionId, string GameKey, long Seed, int MaxTicks, DateTime ExpiresAtUtc, int TicketsLeft);
