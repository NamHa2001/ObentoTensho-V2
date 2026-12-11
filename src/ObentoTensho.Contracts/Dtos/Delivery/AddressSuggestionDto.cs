namespace ObentoTensho.Contracts.Dtos.Delivery;

/// <summary>
/// Một địa chỉ gợi ý. Có <c>Latitude</c>/<c>Longitude</c> thì ghim luôn; chỉ có <c>PlaceId</c> thì gọi address-place để lấy toạ độ.
/// </summary>
public sealed record AddressSuggestionDto(string Label, string? PlaceId, double? Latitude, double? Longitude);
