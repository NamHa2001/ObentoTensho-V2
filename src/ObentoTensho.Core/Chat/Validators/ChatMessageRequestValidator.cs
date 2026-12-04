using FluentValidation;
using ObentoTensho.Contracts.Dtos.Chat;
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
            .Must(h => h is null || h.Count <= ChatLimits.HistoryMaxEntries).WithErrorCode(FieldErrorCodes.TooLong);
        RuleForEach(r => r.History).ChildRules(turn =>
        {
            turn.RuleFor(t => t.Role).IsInEnum().WithErrorCode(FieldErrorCodes.OutOfRange);
            turn.RuleFor(t => t.Text).RequiredText(ChatLimits.HistoryTextMaxLength);
        });
    }
}
