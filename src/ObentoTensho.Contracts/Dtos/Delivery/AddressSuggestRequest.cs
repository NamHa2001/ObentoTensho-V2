namespace ObentoTensho.Contracts.Dtos.Delivery;

/// <summary>
/// Chữ khách đang gõ ở ô địa chỉ giao hàng. <c>SessionToken</c>: mã phiên gõ do trình duyệt sinh (UUID), giữ nguyên tới khi khách
/// chọn một gợi ý để Google tính cả phiên là một lượt.
/// </summary>
public sealed record AddressSuggestRequest(string Query, string? SessionToken = null);
