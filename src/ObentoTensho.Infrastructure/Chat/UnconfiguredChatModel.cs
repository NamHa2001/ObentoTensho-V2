using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Chat.Domain;

namespace ObentoTensho.Infrastructure.Chat;

// Chưa chọn nhà cung cấp AI: không gọi ra ngoài, ChatService trả câu dự phòng
public sealed class UnconfiguredChatModel : IChatModel
{
    public Task<ChatModelReply?> CompleteAsync(ChatPrompt prompt, CancellationToken cancellationToken) => Task.FromResult<ChatModelReply?>(null);
}
