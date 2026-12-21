using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Gaming.Domain;

namespace ObentoTensho.Core.Gaming.Abstractions;

public interface IGameSessionRepository
{
    void Add(GameSession session);

    // Bản được theo dõi; gọi sau khi đã khóa hàng khách (ITicketRepository.LockUserAsync)
    Task<GameSession?> FindAsync(Guid id, CancellationToken cancellationToken);

    // Lượt đang mở (Started) của khách cho game này, bản được theo dõi
    Task<GameSession?> FindOpenAsync(Guid userId, string gameKey, CancellationToken cancellationToken);

    Task<int> CountStartedSinceAsync(Guid userId, string gameKey, DateTime sinceUtc, CancellationToken cancellationToken);

    Task<DateTime?> LastStartedAtAsync(Guid userId, string gameKey, CancellationToken cancellationToken);

    // Điểm cao nhất trong khoảng thời gian của mỗi người chơi còn hoạt động, kèm lúc đạt điểm đó lần đầu (chỉ lượt Accepted)
    Task<IReadOnlyList<(Guid UserId, int Score, DateTime AchievedAtUtc)>> BestScoresAsync(string gameKey, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);

    Task<IReadOnlyList<LeaderboardPlayer>> PlayersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    // Chủ của ván, đọc không theo dõi (để khóa hàng khách trước khi đọc bản được theo dõi)
    Task<Guid?> OwnerAsync(Guid id, CancellationToken cancellationToken);

    // Hàng đợi duyệt của quán: ván theo trạng thái, nộp gần nhất trước
    Task<(IReadOnlyList<GameSession> Items, int Total)> ListAsync(GameSessionStatus status, int page, int pageSize, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, (string FullName, string? Nickname)>> UserNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    // Đóng các lượt quá hạn chưa nộp (BR-GAM-03); trả số lượt đã đóng
    Task<int> ExpireOpenAsync(DateTime nowUtc, CancellationToken cancellationToken);
}
