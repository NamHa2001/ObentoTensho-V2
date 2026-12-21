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

    // Đóng các lượt quá hạn chưa nộp (BR-GAM-03); trả số lượt đã đóng
    Task<int> ExpireOpenAsync(DateTime nowUtc, CancellationToken cancellationToken);
}
