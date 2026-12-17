namespace ObentoTensho.Contracts.Dtos.Gaming;

/// <summary>Kết quả điểm danh nhận vé: <c>Granted</c> = 0 khi hôm nay đã nhận rồi.</summary>
public sealed record DailyTicketDto(int Granted, int Balance);
