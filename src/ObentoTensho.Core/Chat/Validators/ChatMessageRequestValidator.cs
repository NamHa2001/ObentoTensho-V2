using FluentValidation;
using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Menu.Validators;

namespace ObentoTensho.Core.Chat.Validators;

public sealed class ChatMessageRequestValidator : AbstractValidator<ChatMessageRequest>
{
    public ChatMessageRequestValidator()
    {
        RuleFor(r => r.Message).RequiredText(ChatLimits.MessageMaxLength);
        RuleFor(r => r.History)
            .Must(h => h is null || h.Count <= ChatLimits.HistoryMaxEntries).WithErrorCode(FieldErrorCodes.TooLong)
            .Must(Alternates).WithErrorCode(FieldErrorCodes.InvalidFormat);
        RuleForEach(r => r.History).NotNull().WithErrorCode(FieldErrorCodes.Required).ChildRules(turn =>
        {
            turn.RuleFor(t => t.Role).IsInEnum().WithErrorCode(FieldErrorCodes.OutOfRange);
            turn.RuleFor(t => t.Text).RequiredText(ChatLimits.MessageMaxLength).When(t => t.Role == ChatRole.User);
            turn.RuleFor(t => t.Text).RequiredText(ChatLimits.AssistantTextMaxLength).When(t => t.Role != ChatRole.User);
        });
    }

    // Khách, trợ lý, khách, trợ lý…: lượt chẵn là khách, kết thúc bằng câu trả lời để câu hỏi mới nối tiếp đúng lượt
    private static bool Alternates(IReadOnlyList<ChatTurnDto>? history) =>
        history is null || (history.Count % 2 == 0 && history.Select((t, i) => t?.Role == (i % 2 == 0 ? ChatRole.User : ChatRole.Assistant)).All(ok => ok));
}
