namespace ObentoTensho.Contracts.Dtos.Chat;

/// <summary>
/// Máy chủ không lưu hội thoại (D-42) nên trình duyệt gửi kèm các lượt trước trong <c>History</c>.
/// <c>Preview</c> = trang mở bằng <c>?chat=preview</c>; chỉ có tác dụng khi <c>chat.mode</c> là <c>preview</c>.
/// </summary>
public sealed record ChatMessageRequest(string Message, IReadOnlyList<ChatTurnDto>? History, bool Preview);
