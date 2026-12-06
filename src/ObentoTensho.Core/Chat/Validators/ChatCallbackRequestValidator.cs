using FluentValidation;
using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Menu.Validators;
using ObentoTensho.Core.Reservations.Validators;

namespace ObentoTensho.Core.Chat.Validators;

// FR-BOT-06: tên như form liên hệ; SĐT Việt Nam như đặt bàn
public sealed class ChatCallbackRequestValidator : AbstractValidator<ChatCallbackRequest>
{
    public ChatCallbackRequestValidator()
    {
        RuleFor(r => r.Name).RequiredText(100).NoMarkup();
        RuleFor(r => r.Phone).GuestPhone();
        RuleFor(r => r.Token).MaximumLength(ChatLimits.TokenMaxLength);
    }
}
