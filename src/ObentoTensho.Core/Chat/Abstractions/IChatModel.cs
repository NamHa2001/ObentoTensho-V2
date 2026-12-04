using ObentoTensho.Core.Chat.Domain;

namespace ObentoTensho.Core.Chat.Abstractions;

// docs/srs/24 §8: nghiệp vụ không biết nhà cung cấp AI; đổi nhà cung cấp chỉ thêm một lớp ở Infrastructure.
// Trả null khi nhà cung cấp lỗi, quá thời gian hoặc chưa cấu hình; lớp cài đặt tự ghi log lỗi.
public interface IChatModel
{
    Task<ChatModelReply?> CompleteAsync(ChatPrompt prompt, CancellationToken cancellationToken);
}
