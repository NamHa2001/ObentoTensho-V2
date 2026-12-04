using ObentoTensho.Core.Chat.Tools;

namespace ObentoTensho.Core.Chat.Domain;

// Những gì gửi cho mô hình: lời dặn hệ thống, các lượt hội thoại và công cụ được phép gọi
public sealed record ChatPrompt(string Instructions, IReadOnlyList<ChatTurn> Turns, IReadOnlyList<ChatToolDefinition> Tools);
