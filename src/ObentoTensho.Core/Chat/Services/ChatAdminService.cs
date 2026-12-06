using ObentoTensho.Contracts.Dtos;
using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Errors;
using FluentValidation;
using ObentoTensho.Core.Audit.Abstractions;
using ObentoTensho.Core.Audit.Domain;
using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Realtime.Abstractions;
using ObentoTensho.Core.Realtime.Domain;
using ObentoTensho.Core.Time;

namespace ObentoTensho.Core.Chat.Services;

// docs/srs/24 §16 FR-BOT-05, 06: admin xem hội thoại (quyền ChatSupport). Đọc (GET) không đổi dữ liệu; nhân viên mở xem thì
// trang gọi MarkReadAsync (§17 R3). Mở xem không ghi nhật ký (D-52); đánh dấu đã gọi lại có ghi
public sealed class ChatAdminService(
    IChatConversationRepository conversations,
    IUnitOfWork unitOfWork,
    IAuditTrail audit,
    IRealtimeEvents realtime,
    IClock clock,
    IValidator<ChatStaffMessageRequest> validator)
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

    // Số trên icon chat ở thanh trên cùng admin
    public async Task<AdminChatSummaryDto> SummaryAsync(CancellationToken cancellationToken)
    {
        var (needsAttention, callbacks) = await conversations.CountWaitingAsync(cancellationToken);
        return new AdminChatSummaryDto(needsAttention, callbacks);
    }

    public async Task<Result<AdminChatConversationDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await conversations.FindForUpdateAsync(id, cancellationToken) is { } conversation
            ? Result.Success(await ToDtoAsync(conversation, cancellationToken))
            : Result.Failure<AdminChatConversationDto>(ErrorCodes.NotFound);

    // Xóa số chưa xem; nhân viên khác thấy số trên icon giảm ngay (§17 R4)
    public async Task<Result> MarkReadAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await conversations.FindForUpdateAsync(id, cancellationToken) is not { } conversation)
        {
            return Result.Failure(ErrorCodes.NotFound);
        }

        if (conversation.StaffUnread > 0)
        {
            conversation.StaffUnread = 0;
            realtime.Stage(RealtimeMessages.ChatUpdated(id));
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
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
        realtime.Stage(RealtimeMessages.ChatUpdated(id));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(await ToDtoAsync(conversation, cancellationToken));
    }

    // FR-BOT-07: nhân viên gửi tin; AI của cuộc này tạm tắt (D-49: tự bật lại sau 15 phút không hoạt động). Nhật ký không ghi nội dung
    public async Task<Result<AdminChatConversationDto>> SendAsync(Guid id, Guid staffId, ChatStaffMessageRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToFailure<AdminChatConversationDto>();
        }

        if (await conversations.FindForUpdateAsync(id, cancellationToken) is not { } conversation)
        {
            return Result.Failure<AdminChatConversationDto>(ErrorCodes.NotFound);
        }

        var now = clock.UtcNow;
        var message = new ChatMessage { ConversationId = id, Sender = ChatSender.Staff, Text = request.Text.Trim(), StaffId = staffId, CreatedAtUtc = now };
        conversations.Add(message);
        conversation.PauseAi(now);
        conversation.LastMessageAtUtc = now;
        conversation.StaffUnread = 0;
        audit.Record(new AuditEntry("chat.conversation.staff_message", Entity, id.ToString()));
        realtime.Stage(RealtimeMessages.ChatUpdated(id));
        realtime.Stage(RealtimeMessages.ChatToVisitor(id, aiEnabled: false, new ChatMessageDto(message.Sender, message.Text, message.CreatedAtUtc)));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(await ToDtoAsync(conversation, cancellationToken));
    }

    // FR-BOT-08: công tắc AI riêng cuộc này; các cuộc khác không đổi
    public async Task<Result<AdminChatConversationDto>> SetAiAsync(Guid id, bool enabled, CancellationToken cancellationToken)
    {
        if (await conversations.FindForUpdateAsync(id, cancellationToken) is not { } conversation)
        {
            return Result.Failure<AdminChatConversationDto>(ErrorCodes.NotFound);
        }

        if (enabled)
        {
            conversation.ResumeAi();
        }
        else
        {
            conversation.PauseAi(clock.UtcNow);
        }

        audit.Record(new AuditEntry(enabled ? "chat.conversation.ai_enabled" : "chat.conversation.ai_disabled", Entity, id.ToString()));
        realtime.Stage(RealtimeMessages.ChatUpdated(id));
        realtime.Stage(RealtimeMessages.ChatToVisitor(id, enabled, message: null));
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
            conversation.AiActive(clock.UtcNow),
            conversation.AiResumesAtUtc(clock.UtcNow),
            customer,
            conversation.CallbackName,
            conversation.CallbackPhone,
            conversation.CallbackRequestedAtUtc,
            conversation.CallbackDoneAtUtc,
            doneBy,
            messages.Select(m => new AdminChatMessageDto(m.Id, m.Sender, m.Text, m.CreatedAtUtc, m.StaffName)).ToArray());
    }
}
