using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Contracts.Dtos.Chat;

/// <summary>
/// <c>Reply</c> là chữ thường, trang khách hiện bằng nội suy, không dựng HTML (docs/srs/24 §9.3).
/// <c>Token</c> chỉ có khi vừa mở cuộc mới; trình duyệt giữ lại để gửi kèm các câu sau.
/// </summary>
public sealed record ChatReplyDto(string Reply, ChatReplyKind Kind, Guid ConversationId, string? Token);
