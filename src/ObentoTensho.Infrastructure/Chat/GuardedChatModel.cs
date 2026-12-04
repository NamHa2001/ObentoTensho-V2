using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Chat.Domain;

namespace ObentoTensho.Infrastructure.Chat;

// docs/srs/24 §14.5: bọc mọi nhà cung cấp AI. Quá Chat:TimeoutSeconds hoặc lỗi bất kỳ ⇒ ghi log, trả null để ChatService dùng câu dự phòng.
// Khách tự hủy yêu cầu thì để hủy bình thường. Không ghi nội dung câu hỏi vào log (§9.4).
public sealed partial class GuardedChatModel(IChatModel inner, IOptions<ChatOptions> options, ILogger<GuardedChatModel> logger) : IChatModel
{
    public async Task<ChatModelReply?> CompleteAsync(ChatPrompt prompt, CancellationToken cancellationToken)
    {
        var seconds = options.Value.TimeoutSeconds;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
        try
        {
            return await inner.CompleteAsync(prompt, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogTimedOut(logger, seconds);
            return null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            LogFailed(logger, ex);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trợ lý chat: nhà cung cấp AI không trả lời trong {Seconds} giây.")]
    private static partial void LogTimedOut(ILogger logger, int seconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trợ lý chat: gọi nhà cung cấp AI lỗi.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
