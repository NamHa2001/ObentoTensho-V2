namespace ObentoTensho.Contracts.Dtos.Chat;

/// <summary>Cuộc chat của khách, để mở lại khung chat thì hiện tiếp (docs/srs/24 D-48).</summary>
/// <remarks>
/// <c>CallbackRequested</c>: khách đã để lại số, khung chat hiện "quán sẽ gọi lại" thay cho form.
/// <c>AiEnabled</c> false: nhân viên đang trả lời cuộc này.
/// </remarks>
public sealed record ChatConversationDto(Guid Id, IReadOnlyList<ChatMessageDto> Messages, bool CallbackRequested, bool AiEnabled);
