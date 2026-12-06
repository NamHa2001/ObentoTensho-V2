using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Core.Chat.Domain;

// docs/srs/24 §16.3: một cuộc chat của khách. Mã bí mật chỉ lưu bản băm; khách đã đăng nhập thì gắn tài khoản để xóa theo khi xóa tài khoản
public sealed class ChatConversation
{
    // D-49: nhân viên tắt AI mà không gửi tin hay thao tác trong chừng này thì AI tự trả lời lại
    public static readonly TimeSpan StaffIdle = TimeSpan.FromMinutes(15);

    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required string TokenHash { get; init; }

    public Guid? CustomerId { get; init; }

    public ChatConversationStatus Status { get; set; }

    public bool AiEnabled { get; set; } = true;

    // Lần cuối nhân viên gửi tin hoặc tắt AI trong cuộc này
    public DateTime? StaffActiveAtUtc { get; set; }

    public string? CallbackName { get; set; }

    public string? CallbackPhone { get; set; }

    public DateTime? CallbackRequestedAtUtc { get; set; }

    public DateTime? CallbackDoneAtUtc { get; set; }

    public Guid? CallbackDoneBy { get; set; }

    public int StaffUnread { get; set; }

    public required DateTime CreatedAtUtc { get; init; }

    public DateTime LastMessageAtUtc { get; set; }

    public bool AiActive(DateTime nowUtc) => AiEnabled || StaffActiveAtUtc is not { } active || nowUtc - active >= StaffIdle;

    public DateTime? AiResumesAtUtc(DateTime nowUtc) => AiActive(nowUtc) ? null : StaffActiveAtUtc + StaffIdle;

    public void PauseAi(DateTime nowUtc)
    {
        AiEnabled = false;
        StaffActiveAtUtc = nowUtc;
    }

    public void ResumeAi()
    {
        AiEnabled = true;
        StaffActiveAtUtc = null;
    }
}
