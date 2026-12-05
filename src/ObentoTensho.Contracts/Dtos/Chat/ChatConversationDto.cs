namespace ObentoTensho.Contracts.Dtos.Chat;

/// <summary>Cuộc chat của khách, để mở lại khung chat thì hiện tiếp (docs/srs/24 D-48).</summary>
public sealed record ChatConversationDto(Guid Id, IReadOnlyList<ChatMessageDto> Messages);
