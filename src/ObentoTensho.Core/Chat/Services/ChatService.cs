using FluentValidation;
using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Auth.Abstractions;
using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Chat.Tools;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Realtime.Abstractions;
using ObentoTensho.Core.Realtime.Domain;
using ObentoTensho.Core.Settings.Abstractions;
using ObentoTensho.Core.Settings.Domain;
using ObentoTensho.Core.Time;

namespace ObentoTensho.Core.Chat.Services;

// docs/srs/24 §4.1: chatbot trang khách. Tắt hoặc đang preview mà trang không mở bằng ?chat=preview ⇒ như không tồn tại (404).
// Thứ tự: kiểm đầu vào → hết lượt → hạn mức ngày → che SĐT/email → hỏi mô hình, chạy công cụ (tối đa MaxModelCalls lần gọi) → lọc câu trả lời.
// Mô hình lỗi, quá giờ, vòng công cụ không dứt ⇒ câu dự phòng kèm số điện thoại quán, không để lỗi lan ra trang.
// §16: máy chủ giữ lịch sử (bảng ChatConversations, ChatMessages). Trình duyệt chỉ gửi câu mới + mã cuộc; mã thiếu hoặc sai thì mở cuộc mới,
// nên người đoán mã không biết cuộc của người khác có tồn tại hay không. Không giữ kết nối CSDL trong lúc chờ mô hình (§10).
public sealed class ChatService(
    IChatModel model,
    ChatTools tools,
    ChatQuota quota,
    IChatConversationRepository conversations,
    IUnitOfWork unitOfWork,
    ISecureTokenService secureTokens,
    IClock clock,
    IRealtimeEvents realtime,
    ISettingsReader settings,
    IValidator<ChatMessageRequest> validator,
    IValidator<ChatCallbackRequest> callbackValidator)
{
    public const int MaxModelCalls = 4;
    public const int MaxToolCallsPerTurn = 4;

    // Tổng thời gian cho một câu hỏi, gồm mọi lần gọi mô hình và công cụ (mỗi lần gọi mô hình còn bị Chat:TimeoutSeconds cắt riêng)
    public static readonly TimeSpan AnswerDeadline = TimeSpan.FromSeconds(30);

    private const string PhonePlaceholder = "{phone}";
    private const string NoPhoneFallback = "Trợ lý đang nghỉ. Bạn gửi tin cho quán ở trang Liên hệ nhé.";
    private const string TurnLimitText = "Cuộc trò chuyện đã khá dài. Bạn mở cuộc trò chuyện mới để hỏi tiếp nhé.";

    // Mô hình đã gọi offer_callback trong câu đang trả lời
    private bool _callbackOffered;

    public bool IsOpenFor(bool preview) => settings.Get(SettingKeys.ChatMode) switch
    {
        ChatModes.On => true,
        ChatModes.Preview => preview,
        _ => false,
    };

    public async Task<Result<ChatReplyDto>> AskAsync(ChatMessageRequest request, Guid? customerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsOpenFor(request.Preview))
        {
            return Result.Failure<ChatReplyDto>(ErrorCodes.NotFound);
        }

        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToFailure<ChatReplyDto>();
        }

        var conversation = await FindAsync(request.ConversationId, request.Token, cancellationToken);
        var history = conversation is null ? [] : await conversations.ListMessagesAsync(conversation.Id, cancellationToken);
        string? newToken = null;
        if (conversation is null)
        {
            var token = secureTokens.Create();
            newToken = token.Value;
            conversation = new ChatConversation { TokenHash = token.Hash, CustomerId = customerId, CreatedAtUtc = clock.UtcNow };
            conversations.Add(conversation);
        }

        var message = request.Message.Trim();
        var started = clock.UtcNow;
        if (!conversation.AiActive(started))
        {
            // FR-BOT-08: nhân viên đang trả lời; lưu tin, báo nhân viên, không gọi mô hình, không tính hạn mức
            conversations.Add(new ChatMessage { ConversationId = conversation.Id, Sender = ChatSender.Customer, Text = message, CreatedAtUtc = started });
            conversation.LastMessageAtUtc = started;
            conversation.StaffUnread++;
            realtime.Stage(RealtimeMessages.ChatMessage(conversation.Id));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success(new ChatReplyDto(string.Empty, ChatReplyKind.StaffHandling, conversation.Id, newToken));
        }

        if (!conversation.AiEnabled)
        {
            // D-49: nhân viên đã rời quá 15 phút
            conversation.ResumeAi();
        }

        // Hết lượt: không lưu thêm, khách mở cuộc mới. Chỉ đếm câu AI trả lời, không đếm tin nhân viên
        if (history.Count(m => m.Sender == ChatSender.Assistant) >= ChatLimits.MaxUserTurns)
        {
            return Result.Success(new ChatReplyDto(TurnLimitText, ChatReplyKind.TurnLimit, conversation.Id, newToken));
        }

        var (text, kind) = await quota.TryTakeAsync(cancellationToken) ? await ReplyAsync(history, message, cancellationToken) : Fallback();
        var now = clock.UtcNow;
        conversations.Add(new ChatMessage { ConversationId = conversation.Id, Sender = ChatSender.Customer, Text = message, CreatedAtUtc = now });
        conversations.Add(new ChatMessage { ConversationId = conversation.Id, Sender = ChatSender.Assistant, Text = text, CreatedAtUtc = now });
        conversation.LastMessageAtUtc = now;
        conversation.StaffUnread++;
        realtime.Stage(RealtimeMessages.ChatMessage(conversation.Id));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(new ChatReplyDto(text, kind, conversation.Id, newToken));
    }

    // D-48: mở lại khung chat thì hiện tiếp cuộc cũ. Mã sai cũng trả 404 như cuộc không tồn tại
    public async Task<Result<ChatConversationDto>> GetConversationAsync(Guid id, string? token, CancellationToken cancellationToken)
    {
        if (string.Equals(settings.Get(SettingKeys.ChatMode), ChatModes.Off, StringComparison.Ordinal)
            || await FindAsync(id, token, cancellationToken) is not { } conversation)
        {
            return Result.Failure<ChatConversationDto>(ErrorCodes.NotFound);
        }

        var messages = await conversations.ListMessagesAsync(conversation.Id, cancellationToken);
        return Result.Success(new ChatConversationDto(
            conversation.Id,
            messages.Select(m => new ChatMessageDto(m.Sender, m.Text, m.CreatedAtUtc)).ToArray(),
            conversation.Status == ChatConversationStatus.CallbackRequested,
            conversation.AiActive(clock.UtcNow)));
    }

    // Khách vào nhóm realtime của cuộc chat (PublicHub): đúng mã mới được nghe tin nhân viên của cuộc đó
    public async Task<bool> CanWatchAsync(Guid id, string? token, CancellationToken cancellationToken) =>
        !string.Equals(settings.Get(SettingKeys.ChatMode), ChatModes.Off, StringComparison.Ordinal)
        && await FindAsync(id, token, cancellationToken) is not null;

    // FR-BOT-06: khách để lại tên, SĐT. Chưa có cuộc thì mở cuộc mới (khách bấm nút trước khi hỏi). Để lại lần nữa thì ghi đè
    public async Task<Result<ChatCallbackResultDto>> RequestCallbackAsync(ChatCallbackRequest request, Guid? customerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsOpenFor(request.Preview))
        {
            return Result.Failure<ChatCallbackResultDto>(ErrorCodes.NotFound);
        }

        var validation = await callbackValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToFailure<ChatCallbackResultDto>();
        }

        var now = clock.UtcNow;
        var conversation = await FindAsync(request.ConversationId, request.Token, cancellationToken);
        string? newToken = null;
        if (conversation is null)
        {
            var token = secureTokens.Create();
            newToken = token.Value;
            conversation = new ChatConversation { TokenHash = token.Hash, CustomerId = customerId, CreatedAtUtc = now };
            conversations.Add(conversation);
        }

        conversation.CallbackName = request.Name.Trim();
        conversation.CallbackPhone = request.Phone.Trim();
        conversation.CallbackRequestedAtUtc = now;
        conversation.CallbackDoneAtUtc = null;
        conversation.CallbackDoneBy = null;
        conversation.Status = ChatConversationStatus.CallbackRequested;
        conversation.LastMessageAtUtc = now;
        conversation.StaffUnread++;
        realtime.Stage(RealtimeMessages.ChatCallback(conversation.Id));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(new ChatCallbackResultDto(conversation.Id, newToken));
    }

    private async Task<ChatConversation?> FindAsync(Guid? id, string? token, CancellationToken cancellationToken)
    {
        if (id is not { } value || string.IsNullOrEmpty(token) || token.Length > ChatLimits.TokenMaxLength)
        {
            return null;
        }

        var conversation = await conversations.FindForUpdateAsync(value, cancellationToken);
        return conversation is not null && secureTokens.HashEquals(conversation.TokenHash, secureTokens.Hash(token)) ? conversation : null;
    }

    private async Task<(string Text, ChatReplyKind Kind)> ReplyAsync(IReadOnlyList<ChatMessage> history, string message, CancellationToken cancellationToken)
    {
        var phone = settings.Get(SettingKeys.RestaurantPhone);
        var email = settings.Get(SettingKeys.RestaurantEmail);
        _callbackOffered = false;
        var reply = await AnswerAsync(Turns(history, message, phone, email), cancellationToken);
        var clean = reply is null ? string.Empty : ChatReplyFilter.Clean(reply, phone, email, OwnUrls(), [settings.Get(SettingKeys.PaymentAccountNumber)]);
        return clean.Length == 0 ? Fallback() : (clean, _callbackOffered ? ChatReplyKind.CallbackOffer : ChatReplyKind.Answer);
    }

    // CSDL giữ tin gốc (D-47); bản gửi mô hình che SĐT/email. Tin nhân viên tính là lượt trợ lý; tin liền nhau cùng vai gộp
    // một lượt; lời nhắc luôn bắt đầu bằng khách
    private static List<ChatTurn> Turns(IReadOnlyList<ChatMessage> history, string message, string phone, string email)
    {
        var turns = new List<ChatTurn>();
        var all = history.Select(m => (Role: m.Sender == ChatSender.Customer ? ChatRole.User : ChatRole.Assistant, m.Text)).Append((ChatRole.User, message));
        foreach (var (role, text) in all)
        {
            var masked = role == ChatRole.User ? ChatPrivacy.Mask(text, phone, email) : text;
            if (turns.Count == 0 && role != ChatRole.User)
            {
                continue;
            }

            if (turns.Count > 0 && turns[^1].Role == role)
            {
                turns[^1] = new ChatTurn(role, turns[^1].Text + "\n" + masked);
            }
            else
            {
                turns.Add(new ChatTurn(role, masked));
            }
        }

        return turns;
    }

    // null ⇒ dùng câu dự phòng
    private async Task<string?> AnswerAsync(List<ChatTurn> turns, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(AnswerDeadline);
        var instructions = ChatInstructions.For(settings.Get(SettingKeys.RestaurantName));
        try
        {
            for (var call = 0; call < MaxModelCalls; call++)
            {
                var reply = await model.CompleteAsync(new ChatPrompt(instructions, turns, ChatToolCatalog.All), deadline.Token);
                if (reply is null)
                {
                    return null;
                }

                if (reply.ToolCalls.Count == 0)
                {
                    return reply.Text;
                }

                await RunToolsAsync(turns, reply, deadline.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Quá AnswerDeadline
        }

        return null;
    }

    // Lượt trợ lý giữ nguyên các yêu cầu công cụ (kèm ProviderState), lượt khách ngay sau mang kết quả theo đúng thứ tự
    private async Task RunToolsAsync(List<ChatTurn> turns, ChatModelReply reply, CancellationToken cancellationToken)
    {
        var calls = reply.ToolCalls.Take(MaxToolCallsPerTurn).ToArray();
        var results = new List<ChatToolResult>(calls.Length);
        foreach (var call in calls)
        {
            _callbackOffered |= string.Equals(call.Name, ChatToolNames.OfferCallback, StringComparison.Ordinal);
            results.Add(new ChatToolResult(call.Name, await tools.RunAsync(call.Name, call.Arguments, cancellationToken), call.Id));
        }

        turns.Add(new ChatTurn(ChatRole.Assistant, reply.Text ?? string.Empty) { ToolCalls = calls });
        turns.Add(new ChatTurn(ChatRole.User, string.Empty) { ToolResults = results });
    }

    // Trang mạng xã hội của quán (Cài đặt > Mạng xã hội) được phép xuất hiện trong câu trả lời
    private string[] OwnUrls() =>
        [.. ChatLinks.SocialNetworks.Select(n => settings.Get($"social.{n}")).Where(u => u.Length > 0)];

    private (string Text, ChatReplyKind Kind) Fallback()
    {
        var phone = settings.Get(SettingKeys.RestaurantPhone);
        var text = phone.Length == 0
            ? NoPhoneFallback
            : settings.Get(SettingKeys.ChatFallbackText).Replace(PhonePlaceholder, phone, StringComparison.Ordinal);
        return (text, ChatReplyKind.Fallback);
    }
}
