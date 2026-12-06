using FluentValidation;
using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Menu.Validators;

namespace ObentoTensho.Core.Chat.Validators;

public sealed class ChatStaffMessageRequestValidator : AbstractValidator<ChatStaffMessageRequest>
{
    public ChatStaffMessageRequestValidator()
    {
        RuleFor(r => r.Text).RequiredText(ChatLimits.AssistantTextMaxLength);
    }
}
