using Microsoft.EntityFrameworkCore;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Chat.Domain;

namespace ObentoTensho.Infrastructure.Persistence.Repositories;

internal sealed class ChatConversationRepository(AppDbContext db) : IChatConversationRepository
{
    public Task<ChatConversation?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        db.ChatConversations.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ChatMessage>> ListMessagesAsync(Guid conversationId, CancellationToken cancellationToken) =>
        await db.ChatMessages.AsNoTracking().Where(m => m.ConversationId == conversationId).OrderBy(m => m.Id).ToListAsync(cancellationToken);

    public async Task<(IReadOnlyList<ChatConversationSummary> Items, int Total)> ListAsync(bool unreadOnly, ChatConversationStatus? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var source = db.ChatConversations.AsNoTracking().Where(c => (!unreadOnly || c.StaffUnread > 0) && (status == null || c.Status == status));
        var total = await source.CountAsync(cancellationToken);
        var items = await source
            .OrderByDescending(c => c.LastMessageAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id, c.CreatedAtUtc, c.LastMessageAtUtc, c.Status, c.AiEnabled, c.StaffUnread, c.CallbackName, c.CallbackPhone, c.CallbackRequestedAtUtc,
                Count = db.ChatMessages.Count(m => m.ConversationId == c.Id),
                Last = db.ChatMessages.Where(m => m.ConversationId == c.Id).OrderByDescending(m => m.Id).Select(m => new { m.Text, m.Sender }).FirstOrDefault(),
                Name = db.Users.Where(u => u.Id == c.CustomerId).Select(u => u.FullName).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);
        return (items.Select(i => new ChatConversationSummary(i.Id, i.CreatedAtUtc, i.LastMessageAtUtc, i.Status, i.AiEnabled, i.StaffUnread, i.Count, i.Last?.Text, i.Last?.Sender, i.Name, i.CallbackName, i.CallbackPhone, i.CallbackRequestedAtUtc)).ToArray(), total);
    }

    public async Task<(int NeedsAttention, int CallbackRequested)> CountWaitingAsync(CancellationToken cancellationToken)
    {
        var waiting = db.ChatConversations.AsNoTracking().Where(c => c.StaffUnread > 0 || c.Status == ChatConversationStatus.CallbackRequested);
        return (await waiting.CountAsync(cancellationToken), await waiting.CountAsync(c => c.Status == ChatConversationStatus.CallbackRequested, cancellationToken));
    }

    public async Task<IReadOnlyList<ChatMessageView>> ListMessageViewsAsync(Guid conversationId, CancellationToken cancellationToken) =>
        await db.ChatMessages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.Id)
            .Select(m => new ChatMessageView(m.Id, m.Sender, m.Text, m.CreatedAtUtc, db.StaffMembers.Where(s => s.Id == m.StaffId).Select(s => s.FullName).FirstOrDefault()))
            .ToListAsync(cancellationToken);

    public Task<string?> CustomerNameAsync(Guid customerId, CancellationToken cancellationToken) =>
        db.Users.Where(u => u.Id == customerId).Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken);

    public Task<string?> StaffNameAsync(Guid staffId, CancellationToken cancellationToken) =>
        db.StaffMembers.Where(s => s.Id == staffId).Select(s => s.FullName).FirstOrDefaultAsync(cancellationToken);

    public void Add(ChatConversation conversation) => db.ChatConversations.Add(conversation);

    public void Add(ChatMessage message) => db.ChatMessages.Add(message);
}
