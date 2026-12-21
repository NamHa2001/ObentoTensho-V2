using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Core.Gaming.Domain;

// Bảng GameSessions — một lượt chơi do máy chủ mở và chấm (docs/srs/21 §5.2). Mỗi lượt tốn 1 vé, sổ cái ghi mã lượt.
// Score chỉ có khi máy chủ phát lại khớp điểm khách gửi; bảng xếp hạng chỉ lấy lượt Accepted
public sealed class GameSession
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid UserId { get; init; }

    public required string GameKey { get; init; }

    // uint lưu dạng int (giữ nguyên 32 bit)
    public required int Seed { get; init; }

    public GameSessionStatus Status { get; set; } = GameSessionStatus.Started;

    public required DateTime StartedAtUtc { get; init; }

    public required DateTime ExpiresAtUtc { get; init; }

    public DateTime? SubmittedAtUtc { get; set; }

    public int? ClaimedScore { get; set; }

    public int? Score { get; set; }

    public int? Ticks { get; set; }

    // Lý do từ chối/gắn cờ (mã ngắn, xem GameSessionService)
    public string? Reason { get; set; }

    // Idempotency-Key của lần nộp được ghi nhận: nộp lại cùng khóa nhận đúng kết quả cũ (BR-GAM-03)
    public string? IdempotencyKey { get; set; }
}
