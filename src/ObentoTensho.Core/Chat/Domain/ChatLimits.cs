namespace ObentoTensho.Core.Chat.Domain;

// docs/srs/24 BR-BOT-05
public static class ChatLimits
{
    public const int MessageMaxLength = 500;
    public const int MaxUserTurns = 20;

    // Mã cuộc chat do máy chủ sinh; dài hơn chắc chắn là giả
    public const int TokenMaxLength = 100;
    public const int AssistantTextMaxLength = 2000;
}
