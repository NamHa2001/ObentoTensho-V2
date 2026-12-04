using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Contracts.Dtos.Chat;

public sealed record ChatTurnDto(ChatRole Role, string Text);
