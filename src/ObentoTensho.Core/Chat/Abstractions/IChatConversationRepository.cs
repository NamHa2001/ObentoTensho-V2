using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Chat.Domain;

namespace ObentoTensho.Core.Chat.Abstractions;

public interface IChatConversationRepository
{
    Task<ChatConversation?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChatMessage>> ListMessagesAsync(Guid conversationId, CancellationToken cancellationToken);

    // Mới hoạt động lên đầu
    Task<(IReadOnlyList<ChatConversationSummary> Items, int Total)> ListAsync(bool unreadOnly, ChatConversationStatus? status, int page, int pageSize, CancellationToken cancellationToken);

    Task<(int NeedsAttention, int CallbackRequested)> CountWaitingAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<ChatMessageView>> ListMessageViewsAsync(Guid conversationId, CancellationToken cancellationToken);

    Task<string?> CustomerNameAsync(Guid customerId, CancellationToken cancellationToken);

    Task<string?> StaffNameAsync(Guid staffId, CancellationToken cancellationToken);

    void Add(ChatConversation conversation);

    void Add(ChatMessage message);
}
