namespace ObentoTensho.Contracts.Dtos.Chat;

/// <summary><c>Token</c> chỉ có khi vừa mở cuộc mới (khách bấm để lại số trước khi hỏi gì).</summary>
public sealed record ChatCallbackResultDto(Guid ConversationId, string? Token);
