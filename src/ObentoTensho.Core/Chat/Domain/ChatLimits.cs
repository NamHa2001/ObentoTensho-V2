namespace ObentoTensho.Core.Chat.Domain;

// docs/srs/24 BR-BOT-05
public static class ChatLimits
{
    public const int MessageMaxLength = 500;
    public const int MaxUserTurns = 20;

    // Lịch sử do trình duyệt gửi: khách, trợ lý xen kẽ, bắt đầu bằng khách; câu cũ của khách cùng giới hạn câu mới
    public const int HistoryMaxEntries = MaxUserTurns * 2;
    public const int AssistantTextMaxLength = 2000;
}
