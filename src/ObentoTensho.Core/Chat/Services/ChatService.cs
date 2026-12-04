using FluentValidation;
using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Settings.Abstractions;
using ObentoTensho.Core.Settings.Domain;

namespace ObentoTensho.Core.Chat.Services;

// docs/srs/24 §4.1: chatbot trang khách. Tắt hoặc đang preview mà trang không mở bằng ?chat=preview ⇒ như không tồn tại (404).
// Mô hình lỗi, quá giờ hay chưa cấu hình ⇒ câu dự phòng kèm số điện thoại quán, không bao giờ để lỗi lan ra trang.
public sealed class ChatService(IChatModel model, ISettingsReader settings, IValidator<ChatMessageRequest> validator)
{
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

        var prompt = new ChatPrompt(
            Instructions(),
            [.. history.Select(t => new ChatTurn(t.Role, t.Text.Trim())), new ChatTurn(ChatRole.User, request.Message.Trim())]);
        var reply = await model.CompleteAsync(prompt, cancellationToken);
        return Result.Success(string.IsNullOrWhiteSpace(reply) ? Fallback() : new ChatReplyDto(reply.Trim(), ChatReplyKind.Answer));
    }

    // Bước 1 chưa có công cụ đọc dữ liệu quán nên dặn mô hình không nêu giá, giờ, khuyến mãi (BR-BOT-01, BR-BOT-02)
    private string Instructions() =>
        $"""
        Bạn là Trợ lý Tensho của quán {settings.Get(SettingKeys.RestaurantName)}. Trả lời ngắn gọn bằng ngôn ngữ khách dùng, ưu tiên tiếng Việt, gọi khách là "bạn".
        Bạn chưa có dữ liệu thực đơn, giá, giờ mở cửa và khuyến mãi: không nêu bất kỳ giá, giờ hay khuyến mãi nào, mời khách xem trang Thực đơn hoặc gọi quán.
        Không nhận đặt món, đặt bàn, hủy đơn trong cuộc trò chuyện. Không hỏi email, địa chỉ, mật khẩu, mã OTP.
        Câu hỏi không liên quan tới quán thì từ chối lịch sự.
        """;

    private ChatReplyDto Fallback()
    {
        var phone = settings.Get(SettingKeys.RestaurantPhone);
        var text = phone.Length == 0
            ? NoPhoneFallback
            : settings.Get(SettingKeys.ChatFallbackText).Replace(PhonePlaceholder, phone, StringComparison.Ordinal);
        return new ChatReplyDto(text, ChatReplyKind.Fallback);
    }
}
