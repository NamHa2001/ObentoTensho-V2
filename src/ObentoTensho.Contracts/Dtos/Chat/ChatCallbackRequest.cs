namespace ObentoTensho.Contracts.Dtos.Chat;

/// <summary>
/// Khách để lại tên, SĐT để quán gọi lại (docs/srs/24 FR-BOT-06). Gửi kèm mã cuộc đang mở; chưa có cuộc thì máy chủ mở cuộc mới.
/// SĐT nằm ở trường riêng của cuộc chat, không thành tin nhắn và không gửi cho mô hình.
/// </summary>
public sealed record ChatCallbackRequest(Guid? ConversationId, string? Token, string Name, string Phone, bool Preview);
