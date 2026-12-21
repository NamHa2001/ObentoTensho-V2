namespace ObentoTensho.Contracts.Dtos.Gaming;

/// <summary>Điểm client tính và chuỗi thao tác dạng cặp phẳng <c>[nhịp, làn, nhịp, làn, …]</c> để máy chủ phát lại.</summary>
public sealed record SubmitGameRequest(int Score, int[]? Moves);
