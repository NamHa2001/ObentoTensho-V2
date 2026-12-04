namespace ObentoTensho.Core.Chat.Domain;

// Những gì gửi cho mô hình: lời dặn hệ thống và các lượt hội thoại, lượt cuối là câu hỏi của khách
public sealed record ChatPrompt(string Instructions, IReadOnlyList<ChatTurn> Turns);
