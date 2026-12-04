using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Core.Chat.Domain;

// Một lượt gửi mô hình. Lượt trợ lý có thể kèm yêu cầu công cụ; lượt khách ngay sau đó mang kết quả công cụ
public sealed record ChatTurn(ChatRole Role, string Text)
{
    public IReadOnlyList<ChatToolCall> ToolCalls { get; init; } = [];

    public IReadOnlyList<ChatToolResult> ToolResults { get; init; } = [];
}
