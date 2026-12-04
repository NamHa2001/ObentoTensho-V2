using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Core.Chat.Domain;

public sealed record ChatTurn(ChatRole Role, string Text);
