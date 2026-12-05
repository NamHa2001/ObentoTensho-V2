using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Core.Chat.Domain;

// docs/srs/24 §16.3: một cuộc chat của khách. Mã bí mật chỉ lưu bản băm; khách đã đăng nhập thì gắn tài khoản để xóa theo khi xóa tài khoản
public sealed class ChatConversation
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required string TokenHash { get; init; }

    public Guid? CustomerId { get; init; }

    public ChatConversationStatus Status { get; set; }

    public bool AiEnabled { get; set; } = true;

    public string? CallbackName { get; set; }

    public string? CallbackPhone { get; set; }

    public DateTime? CallbackRequestedAtUtc { get; set; }

    public DateTime? CallbackDoneAtUtc { get; set; }

    public Guid? CallbackDoneBy { get; set; }

    public int StaffUnread { get; set; }

    public required DateTime CreatedAtUtc { get; init; }

    public DateTime LastMessageAtUtc { get; set; }
}
