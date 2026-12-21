using ObentoTensho.Core.Gaming.Domain;

namespace ObentoTensho.Core.Gaming.Abstractions;

// docs/srs/21 §8: bản phái sinh của bảng xếp hạng (Redis ZSET). Nguồn sự thật là GameSessions trong SQL; cache trống, chưa bật
// hoặc lỗi thì nơi gọi đọc SQL rồi dựng lại (GAM-NFR-01). Các hàm không ném lỗi Redis
public interface ILeaderboardCache
{
    // Ghi điểm mới nếu cao hơn điểm đang giữ. Bỏ qua khi mùa chưa được dựng (lần đọc sau dựng lại từ SQL, đã gồm điểm này)
    Task RecordAsync(string key, Guid userId, double composite, CancellationToken cancellationToken);

    // null: chưa dựng, chưa bật hoặc lỗi
    Task<LeaderboardSnapshot?> ReadAsync(string key, int top, Guid? userId, CancellationToken cancellationToken);

    Task ReplaceAsync(string key, IReadOnlyList<LeaderboardStanding> standings, DateTime expiresAtUtc, CancellationToken cancellationToken);
}
