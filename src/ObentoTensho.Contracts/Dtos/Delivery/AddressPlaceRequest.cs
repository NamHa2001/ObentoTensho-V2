namespace ObentoTensho.Contracts.Dtos.Delivery;

/// <summary>Gợi ý khách vừa chọn (chưa có toạ độ) để lấy toạ độ ghim lên bản đồ; cùng <c>SessionToken</c> với lúc gõ.</summary>
public sealed record AddressPlaceRequest(string PlaceId, string? SessionToken = null);
