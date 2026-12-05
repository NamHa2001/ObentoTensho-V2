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
        RuleFor(r => r.Token).MaximumLength(ChatLimits.TokenMaxLength).WithErrorCode(FieldErrorCodes.TooLong);
    }
}
