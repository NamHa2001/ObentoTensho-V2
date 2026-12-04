namespace ObentoTensho.Core.Chat.Domain;

// docs/srs/24 BR-BOT-05
public static class ChatLimits
{
    public const int MessageMaxLength = 500;
    public const int MaxUserTurns = 20;

    // Lịch sử do trình duyệt gửi: mỗi lượt khách một câu trả lời, câu trả lời dài hơn câu hỏi
    public const int HistoryMaxEntries = MaxUserTurns * 2;
    public const int HistoryTextMaxLength = 4000;
}
