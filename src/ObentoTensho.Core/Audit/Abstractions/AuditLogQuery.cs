namespace ObentoTensho.Core.Audit.Abstractions;

// BR-STF-14: mốc thời gian đã đổi sang UTC theo ngày VN; ToUtc là mốc loại trừ
// Action: mã đầy đủ ("auth.staff.login_failed") hoặc phân hệ ("orders", khớp mọi hành động "orders.…")
public sealed record AuditLogQuery(Guid? ActorId, string? EntityType, string? EntityId, string? Action, DateTime? FromUtc, DateTime? ToUtc, int Page, int PageSize);
