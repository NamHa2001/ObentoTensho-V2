using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Contracts.Dtos.Chat;

public sealed record AdminChatConversationDto(
    Guid Id,
    DateTime CreatedAtUtc,
    DateTime LastMessageAtUtc,
    ChatConversationStatus Status,
    bool AiEnabled,
    string? CustomerName,
    IReadOnlyList<AdminChatMessageDto> Messages);
