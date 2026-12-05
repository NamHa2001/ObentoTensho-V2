using ObentoTensho.Core.Chat.Domain;

namespace ObentoTensho.Core.Chat.Abstractions;

public interface IChatConversationRepository
{
    Task<ChatConversation?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChatMessage>> ListMessagesAsync(Guid conversationId, CancellationToken cancellationToken);

    void Add(ChatConversation conversation);

    void Add(ChatMessage message);
}
