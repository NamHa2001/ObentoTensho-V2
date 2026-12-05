using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Contracts.Dtos.Chat;

public sealed record ChatMessageDto(ChatSender Sender, string Text, DateTime CreatedAtUtc);
