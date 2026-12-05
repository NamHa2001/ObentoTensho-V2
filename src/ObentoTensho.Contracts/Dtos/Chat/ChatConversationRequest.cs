namespace ObentoTensho.Contracts.Dtos.Chat;

/// <summary>Đọc lại cuộc chat bằng mã cuộc. Gửi trong thân POST để mã không nằm trong URL và log.</summary>
public sealed record ChatConversationRequest(Guid ConversationId, string Token);
