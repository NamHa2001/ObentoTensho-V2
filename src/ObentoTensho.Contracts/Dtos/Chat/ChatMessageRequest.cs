namespace ObentoTensho.Contracts.Dtos.Chat;

/// <summary>
/// Máy chủ giữ lịch sử (docs/srs/24 §16): trình duyệt chỉ gửi câu mới kèm <c>ConversationId</c> và <c>Token</c> của cuộc đang mở;
/// thiếu hoặc sai thì máy chủ mở cuộc mới. <c>Preview</c> = trang mở bằng <c>?chat=preview</c>; chỉ có tác dụng khi <c>chat.mode</c> là <c>preview</c>.
/// </summary>
public sealed record ChatMessageRequest(string Message, Guid? ConversationId, string? Token, bool Preview);
