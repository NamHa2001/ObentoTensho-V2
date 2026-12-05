using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Core.Chat.Domain;

// docs/srs/24 §16.3, D-47: tin khách lưu bản gốc; bản gửi mô hình được che SĐT/email lúc dựng lời nhắc
public sealed class ChatMessage
{
    public long Id { get; private set; }

    public required Guid ConversationId { get; init; }

    public required ChatSender Sender { get; init; }

    public required string Text { get; init; }

    public Guid? StaffId { get; init; }

    public required DateTime CreatedAtUtc { get; init; }
}
