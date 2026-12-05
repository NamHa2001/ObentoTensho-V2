using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Contracts.Dtos.Chat;

public sealed record AdminChatMessageDto(long Id, ChatSender Sender, string Text, DateTime CreatedAtUtc, string? StaffName);
