namespace ObentoTensho.Core.Chat.Domain;

// Mô hình trả chữ, hoặc yêu cầu chạy công cụ (ToolCalls không rỗng) rồi hỏi lại
public sealed record ChatModelReply(string? Text, IReadOnlyList<ChatToolCall> ToolCalls);
