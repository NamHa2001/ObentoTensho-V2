using ObentoTensho.Contracts.Dtos;
using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Audit.Abstractions;
using ObentoTensho.Core.Audit.Domain;
using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Time;

namespace ObentoTensho.Core.Chat.Services;

// docs/srs/24 §16 FR-BOT-05, 06: admin xem hội thoại (quyền ChatSupport). Mở xem một cuộc thì xóa số chưa đọc của cuộc đó;
// đánh dấu đã gọi lại có ghi nhật ký thao tác
public sealed class ChatAdminService(IChatConversationRepository conversations, IUnitOfWork unitOfWork, IAuditTrail audit, IClock clock)
{
    public const int MaxPageSize = 50;
    private const string Entity = "chat_conversation";

    public async Task<PagedResponse<AdminChatConversationListItemDto>> ListAsync(bool unreadOnly, ChatConversationStatus? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var (items, total) = await conversations.ListAsync(unreadOnly, status, page, pageSize, cancellationToken);
        return new PagedResponse<AdminChatConversationListItemDto>(
            items.Select(c => new AdminChatConversationListItemDto(
                c.Id, c.CreatedAtUtc, c.LastMessageAtUtc, c.Status, c.AiEnabled, c.StaffUnread, c.MessageCount, c.LastMessage, c.LastSender, c.CustomerName,
                c.CallbackName, c.CallbackPhone, c.CallbackRequestedAtUtc)).ToArray(),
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

        return Result.Success(await ToDtoAsync(conversation, cancellationToken));
    }

    // FR-BOT-06: chỉ cuộc đang chờ gọi lại; khách để lại số lần nữa thì cuộc quay về chờ
    public async Task<Result<AdminChatConversationDto>> MarkCallbackDoneAsync(Guid id, Guid staffId, CancellationToken cancellationToken)
    {
        if (await conversations.FindForUpdateAsync(id, cancellationToken) is not { } conversation)
        {
            return Result.Failure<AdminChatConversationDto>(ErrorCodes.NotFound);
        }

        if (conversation.Status != ChatConversationStatus.CallbackRequested)
        {
            return Result.Failure<AdminChatConversationDto>(ErrorCodes.InvalidTransition);
        }

        conversation.Status = ChatConversationStatus.CallbackDone;
        conversation.CallbackDoneAtUtc = clock.UtcNow;
        conversation.CallbackDoneBy = staffId;
        audit.Record(new AuditEntry("chat.conversation.callback_done", Entity, id.ToString()));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(await ToDtoAsync(conversation, cancellationToken));
    }

    private async Task<AdminChatConversationDto> ToDtoAsync(ChatConversation conversation, CancellationToken cancellationToken)
    {
        var messages = await conversations.ListMessageViewsAsync(conversation.Id, cancellationToken);
        var customer = conversation.CustomerId is { } customerId ? await conversations.CustomerNameAsync(customerId, cancellationToken) : null;
        var doneBy = conversation.CallbackDoneBy is { } staffId ? await conversations.StaffNameAsync(staffId, cancellationToken) : null;
        return new AdminChatConversationDto(
            conversation.Id,
            conversation.CreatedAtUtc,
            conversation.LastMessageAtUtc,
            conversation.Status,
            conversation.AiEnabled,
            customer,
            conversation.CallbackName,
            conversation.CallbackPhone,
            conversation.CallbackRequestedAtUtc,
            conversation.CallbackDoneAtUtc,
            doneBy,
            messages.Select(m => new AdminChatMessageDto(m.Id, m.Sender, m.Text, m.CreatedAtUtc, m.StaffName)).ToArray());
    }
}
