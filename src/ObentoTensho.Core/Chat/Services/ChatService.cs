using FluentValidation;
using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Chat.Tools;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Settings.Abstractions;
using ObentoTensho.Core.Settings.Domain;

namespace ObentoTensho.Core.Chat.Services;

// docs/srs/24 §4.1: chatbot trang khách. Tắt hoặc đang preview mà trang không mở bằng ?chat=preview ⇒ như không tồn tại (404).
// Thứ tự: kiểm đầu vào → hết lượt → hạn mức ngày → che SĐT/email → hỏi mô hình, chạy công cụ (tối đa MaxModelCalls lần gọi) → lọc câu trả lời.
// Mô hình lỗi, quá giờ, vòng công cụ không dứt ⇒ câu dự phòng kèm số điện thoại quán, không để lỗi lan ra trang.
public sealed class ChatService(
    IChatModel model,
    ChatTools tools,
    ChatQuota quota,
    ISettingsReader settings,
    IValidator<ChatMessageRequest> validator)
{
    public const int MaxModelCalls = 4;
    public const int MaxToolCallsPerTurn = 4;

    // Tổng thời gian cho một câu hỏi, gồm mọi lần gọi mô hình và công cụ (mỗi lần gọi mô hình còn bị Chat:TimeoutSeconds cắt riêng)
    public static readonly TimeSpan AnswerDeadline = TimeSpan.FromSeconds(30);

    private const string PhonePlaceholder = "{phone}";
    private const string NoPhoneFallback = "Trợ lý đang nghỉ. Bạn gửi tin cho quán ở trang Liên hệ nhé.";
    private const string TurnLimitText = "Cuộc trò chuyện đã khá dài. Bạn mở cuộc trò chuyện mới để hỏi tiếp nhé.";

    public bool IsOpenFor(bool preview) => settings.Get(SettingKeys.ChatMode) switch
    {
        ChatModes.On => true,
        ChatModes.Preview => preview,
        _ => false,
    };

    public async Task<Result<ChatReplyDto>> AskAsync(ChatMessageRequest request, CancellationToken cancellationToken)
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

        var history = request.History ?? [];
        if (history.Count(t => t.Role == ChatRole.User) >= ChatLimits.MaxUserTurns)
        {
            return Result.Success(new ChatReplyDto(TurnLimitText, ChatReplyKind.TurnLimit));
        }

        if (!await quota.TryTakeAsync(cancellationToken))
        {
            return Result.Success(Fallback());
        }

        var phone = settings.Get(SettingKeys.RestaurantPhone);
        var email = settings.Get(SettingKeys.RestaurantEmail);
        List<ChatTurn> turns =
        [
            .. history.Select(t => new ChatTurn(t.Role, ChatPrivacy.Mask(t.Text.Trim(), phone, email))),
            new ChatTurn(ChatRole.User, ChatPrivacy.Mask(request.Message.Trim(), phone, email)),
        ];
        var reply = await AnswerAsync(turns, cancellationToken);
        var clean = reply is null ? string.Empty : ChatReplyFilter.Clean(reply, phone, email, OwnUrls(), [settings.Get(SettingKeys.PaymentAccountNumber)]);
        return Result.Success(clean.Length == 0 ? Fallback() : new ChatReplyDto(clean, ChatReplyKind.Answer));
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
            results.Add(new ChatToolResult(call.Name, await tools.RunAsync(call.Name, call.Arguments, cancellationToken), call.Id));
        }

        turns.Add(new ChatTurn(ChatRole.Assistant, reply.Text ?? string.Empty) { ToolCalls = calls });
        turns.Add(new ChatTurn(ChatRole.User, string.Empty) { ToolResults = results });
    }

    // Trang mạng xã hội của quán (Cài đặt > Mạng xã hội) được phép xuất hiện trong câu trả lời
    private string[] OwnUrls() =>
        [.. ChatLinks.SocialNetworks.Select(n => settings.Get($"social.{n}")).Where(u => u.Length > 0)];

    private ChatReplyDto Fallback()
    {
        var phone = settings.Get(SettingKeys.RestaurantPhone);
        var text = phone.Length == 0
            ? NoPhoneFallback
            : settings.Get(SettingKeys.ChatFallbackText).Replace(PhonePlaceholder, phone, StringComparison.Ordinal);
        return new ChatReplyDto(text, ChatReplyKind.Fallback);
    }
}
