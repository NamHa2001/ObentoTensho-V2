namespace ObentoTensho.Core.Chat.Domain;

// Kết quả công cụ (JSON) trả lại cho mô hình; CallId khớp ChatToolCall.Id nếu nhà cung cấp có
public sealed record ChatToolResult(string Name, string Content, string? CallId = null);
