using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Core.Chat.Domain;

public sealed record ChatMessageView(long Id, ChatSender Sender, string Text, DateTime CreatedAtUtc, string? StaffName);
