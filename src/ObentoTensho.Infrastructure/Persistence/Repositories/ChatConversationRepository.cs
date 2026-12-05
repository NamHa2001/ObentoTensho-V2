using Microsoft.EntityFrameworkCore;
using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Chat.Domain;

namespace ObentoTensho.Infrastructure.Persistence.Repositories;

internal sealed class ChatConversationRepository(AppDbContext db) : IChatConversationRepository
{
    public Task<ChatConversation?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        db.ChatConversations.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ChatMessage>> ListMessagesAsync(Guid conversationId, CancellationToken cancellationToken) =>
        await db.ChatMessages.AsNoTracking().Where(m => m.ConversationId == conversationId).OrderBy(m => m.Id).ToListAsync(cancellationToken);

    public void Add(ChatConversation conversation) => db.ChatConversations.Add(conversation);

    public void Add(ChatMessage message) => db.ChatMessages.Add(message);
}
