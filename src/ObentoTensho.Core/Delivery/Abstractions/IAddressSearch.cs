using ObentoTensho.Contracts.Dtos.Delivery;

namespace ObentoTensho.Core.Delivery.Abstractions;

// Gợi ý địa chỉ khi khách gõ (như các app giao đồ ăn), ưu tiên quanh quán. null ⇒ dịch vụ bản đồ lỗi
public interface IAddressSearch
{
    Task<IReadOnlyList<AddressSuggestionDto>?> SuggestAsync(string query, string near, string? sessionToken, CancellationToken cancellationToken);

    // Toạ độ của gợi ý chỉ có PlaceId; null ⇒ không tìm thấy hoặc dịch vụ lỗi
    Task<AddressSuggestionDto?> PlaceAsync(string placeId, string? sessionToken, CancellationToken cancellationToken);
}
