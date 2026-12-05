using ObentoTensho.Contracts.Dtos;
using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Common;

namespace ObentoTensho.Core.Chat.Services;

// docs/srs/24 §16 FR-BOT-05: admin xem hội thoại (quyền ChatSupport). Mở xem một cuộc thì xóa số chưa đọc của cuộc đó
public sealed class ChatAdminService(IChatConversationRepository conversations, IUnitOfWork unitOfWork)
{
    public const int MaxPageSize = 50;

    public async Task<PagedResponse<AdminChatConversationListItemDto>> ListAsync(bool unreadOnly, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var (items, total) = await conversations.ListAsync(unreadOnly, page, pageSize, cancellationToken);
        return new PagedResponse<AdminChatConversationListItemDto>(
            items.Select(c => new AdminChatConversationListItemDto(c.Id, c.CreatedAtUtc, c.LastMessageAtUtc, c.Status, c.AiEnabled, c.StaffUnread, c.MessageCount, c.LastMessage, c.LastSender, c.CustomerName)).ToArray(),
            new PageMeta(page, pageSize, total));
    }

    public async Task<Result<AdminChatConversationDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await conversations.FindForUpdateAsync(id, cancellationToken) is not { } conversation)
        {
            return Result.Failure<AdminChatConversationDto>(ErrorCodes.NotFound);
        }

        if (conversation.StaffUnread > 0)
        {
            conversation.StaffUnread = 0;
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var messages = await conversations.ListMessageViewsAsync(id, cancellationToken);
        var customer = conversation.CustomerId is { } customerId ? await conversations.CustomerNameAsync(customerId, cancellationToken) : null;
        return Result.Success(new AdminChatConversationDto(
            conversation.Id,
            conversation.CreatedAtUtc,
            conversation.LastMessageAtUtc,
            conversation.Status,
            conversation.AiEnabled,
            customer,
            messages.Select(m => new AdminChatMessageDto(m.Id, m.Sender, m.Text, m.CreatedAtUtc, m.StaffName)).ToArray()));
    }
}
