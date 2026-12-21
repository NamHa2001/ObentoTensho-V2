using ObentoTensho.Core.Common;
using ObentoTensho.Core.Gaming.Abstractions;
using ObentoTensho.Core.Time;

namespace ObentoTensho.Core.Gaming.Services;

// docs/srs/21 §5.2 bước 5: lượt quá hạn không nộp ⇒ Expired, vé không hoàn (BR-GAM-07)
public sealed class GameSessionExpiryJob(IGameSessionRepository sessions, IClock clock) : IRecurringJob
{
    public string Name => "game.sessions.expire";

    public TimeSpan Interval => TimeSpan.FromMinutes(5);

    public Task<int> RunAsync(CancellationToken cancellationToken) => sessions.ExpireOpenAsync(clock.UtcNow, cancellationToken);
}
