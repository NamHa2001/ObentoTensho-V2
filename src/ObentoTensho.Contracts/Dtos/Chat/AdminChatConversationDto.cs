using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Contracts.Dtos.Chat;

public sealed record AdminChatConversationDto(
    Guid Id,
    DateTime CreatedAtUtc,
    DateTime LastMessageAtUtc,
    ChatConversationStatus Status,
    bool AiEnabled,
    DateTime? AiResumesAtUtc,
    string? CustomerName,
    string? CallbackName,
    string? CallbackPhone,
    DateTime? CallbackRequestedAtUtc,
    DateTime? CallbackDoneAtUtc,
    string? CallbackDoneByName,
    IReadOnlyList<AdminChatMessageDto> Messages);
