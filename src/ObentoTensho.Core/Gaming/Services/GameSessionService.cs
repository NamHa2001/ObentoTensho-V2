using System.Security.Cryptography;
using ObentoTensho.Contracts.Dtos.Gaming;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Gaming.Abstractions;
using ObentoTensho.Core.Gaming.Domain;
using ObentoTensho.Core.Time;

namespace ObentoTensho.Core.Gaming.Services;

// docs/srs/21 §5.2: máy chủ mở lượt (trừ 1 vé, cấp seed) và chấm điểm bằng cách phát lại chuỗi thao tác (SEC-30).
// Mọi bước chạy sau khi khóa hàng khách nên bấm "Chơi" nhiều lần cùng lúc chỉ mở một lượt, trừ một vé
public sealed class GameSessionService(
    IGameSessionRepository sessions,
    ITicketRepository tickets,
    TicketLedger ledger,
    GameLeaderboardService leaderboard,
    GameSettings settings,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public const int MaxIdempotencyKeyLength = 64;

    // BR-GAM-02: thời gian chờ giữa hai lượt
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(3);

    // BR-GAM-03: hạn nộp = thời lượng tối đa của ván + thời gian dự phòng cho mạng chậm
    public static readonly TimeSpan SubmitGrace = TimeSpan.FromSeconds(60);

    // BR-GAM-04 (b): thời gian thực từ lúc mở lượt tới lúc nộp phải ít nhất 90% thời lượng ván đã phát lại
    private const int MinRealTimePercent = 90;

    // Lý do lưu ở cột Reason
    public const string ReasonInvalidMoves = "invalid-moves";
    public const string ReasonScoreMismatch = "score-mismatch";
    public const string ReasonTooFast = "too-fast";

    public async Task<Result<GameSessionDto>> StartAsync(Guid userId, string gameKey, CancellationToken cancellationToken)
    {
        if (!string.Equals(gameKey, SushiCatch.Key, StringComparison.Ordinal))
        {
            return Result.Failure<GameSessionDto>(ErrorCodes.NotFound);
        }

        if (!settings.Enabled)
        {
            return Result.Failure<GameSessionDto>(ErrorCodes.GameDisabled);
        }

        return await unitOfWork.TryInTransactionAsync(ct => OpenAsync(userId, gameKey, ct), cancellationToken);
    }

    public async Task<Result<GameResultDto>> SubmitAsync(Guid userId, Guid sessionId, string? idempotencyKey, SubmitGameRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            errors["idempotencyKey"] = [FieldErrorCodes.Required];
        }
        else if (idempotencyKey.Length > MaxIdempotencyKeyLength)
        {
            errors["idempotencyKey"] = [FieldErrorCodes.TooLong];
        }

        if (request.Moves is null)
        {
            errors["moves"] = [FieldErrorCodes.Required];
        }
        else if (request.Moves.Length > SushiCatch.MaxMoves * 2)
        {
            errors["moves"] = [FieldErrorCodes.TooLong];
        }

        if (request.Score < 0)
        {
            errors["score"] = [FieldErrorCodes.OutOfRange];
        }

        if (errors.Count > 0)
        {
            return Result.Failure<GameResultDto>(ErrorCodes.ValidationFailed, errors);
        }

        var graded = await unitOfWork.TryInTransactionAsync(ct => GradeAsync(userId, sessionId, idempotencyKey!, request.Score, request.Moves!, ct), cancellationToken);

        // Lên bảng xếp hạng sau khi đã commit; ghi trùng khi nộp lại cùng khóa không sao vì Redis chỉ giữ điểm cao hơn
        if (graded.IsSuccess && graded.Value is { Status: GameSessionStatus.Accepted, Score: { } score, SubmittedAtUtc: { } at })
        {
            await leaderboard.RecordAsync(SushiCatch.Key, userId, score, at, cancellationToken);
        }

        return graded;
    }

    private async Task<Result<GameSessionDto>> OpenAsync(Guid userId, string gameKey, CancellationToken cancellationToken)
    {
        if (await tickets.LockUserAsync(userId, cancellationToken) is not { IsDeleted: false, IsActive: true } user)
        {
            return Result.Failure<GameSessionDto>(ErrorCodes.NotFound);
        }

        // BR-GAM-09
        if (!user.IsEmailVerified)
        {
            return Result.Failure<GameSessionDto>(ErrorCodes.EmailNotVerified);
        }

        var now = clock.UtcNow;
        if (await sessions.FindOpenAsync(userId, gameKey, cancellationToken) is { } open)
        {
            if (open.ExpiresAtUtc > now)
            {
                return Result.Failure<GameSessionDto>(ErrorCodes.GameSessionOpen);
            }

            // Lượt cũ quá hạn mà việc định kỳ chưa kịp đóng: đóng luôn, vé không hoàn (docs/srs/21 §5.2 bước 5)
            open.Status = GameSessionStatus.Expired;
        }

        var startOfDay = clock.ToUtc(clock.TodayLocal, TimeOnly.MinValue);
        if (await sessions.CountStartedSinceAsync(userId, gameKey, startOfDay, cancellationToken) >= settings.PlaysPerDay)
        {
            return Result.Failure<GameSessionDto>(ErrorCodes.GameDailyLimit);
        }

        if (await sessions.LastStartedAtAsync(userId, gameKey, cancellationToken) is { } last && last + Cooldown > now)
        {
            return Result.Failure<GameSessionDto>(ErrorCodes.GameCooldown);
        }

        var session = new GameSession
        {
            UserId = userId,
            GameKey = gameKey,
            Seed = BitConverter.ToInt32(RandomNumberGenerator.GetBytes(sizeof(int))),
            StartedAtUtc = now,
            ExpiresAtUtc = now + TimeSpan.FromSeconds(SushiCatch.MaxTicks / SushiCatch.TicksPerSecond) + SubmitGrace,
        };

        if (!await ledger.SpendAsync(userId, session.Id.ToString("N"), 1, cancellationToken))
        {
            return Result.Failure<GameSessionDto>(ErrorCodes.GameNoTickets);
        }

        sessions.Add(session);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var left = await tickets.BalanceAsync(userId, now, cancellationToken);
        return Result.Success(new GameSessionDto(session.Id, gameKey, (uint)session.Seed, SushiCatch.MaxTicks, session.ExpiresAtUtc, left));
    }

    private async Task<Result<GameResultDto>> GradeAsync(Guid userId, Guid sessionId, string idempotencyKey, int claimedScore, int[] moves, CancellationToken cancellationToken)
    {
        if (await tickets.LockUserAsync(userId, cancellationToken) is null
            || await sessions.FindAsync(sessionId, cancellationToken) is not { } session
            || session.UserId != userId)
        {
            return Result.Failure<GameResultDto>(ErrorCodes.NotFound);
        }

        // BR-GAM-03: nộp một lần; gửi lại cùng khóa (mất mạng lúc nhận trả lời) nhận đúng kết quả cũ
        if (session.Status != GameSessionStatus.Started)
        {
            return string.Equals(session.IdempotencyKey, idempotencyKey, StringComparison.Ordinal)
                ? Result.Success(ToDto(session))
                : Result.Failure<GameResultDto>(session.Status == GameSessionStatus.Expired ? ErrorCodes.GameSessionExpired : ErrorCodes.GameSessionClosed);
        }

        var now = clock.UtcNow;
        if (now > session.ExpiresAtUtc)
        {
            return Result.Failure<GameResultDto>(ErrorCodes.GameSessionExpired);
        }

        var result = SushiCatch.Replay((uint)session.Seed, moves);
        (session.Status, session.Reason) = result switch
        {
            null => (GameSessionStatus.Rejected, ReasonInvalidMoves),
            _ when result.Score != claimedScore => (GameSessionStatus.Rejected, ReasonScoreMismatch),
            _ when (now - session.StartedAtUtc).TotalMilliseconds * 100 < result.Ticks * (1000.0 / SushiCatch.TicksPerSecond) * MinRealTimePercent
                => (GameSessionStatus.Flagged, ReasonTooFast),
            _ => (GameSessionStatus.Accepted, null),
        };

        session.Score = result?.Score;
        session.Ticks = result?.Ticks;
        session.ClaimedScore = claimedScore;
        session.SubmittedAtUtc = now;
        session.IdempotencyKey = idempotencyKey;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(ToDto(session));
    }

    private static GameResultDto ToDto(GameSession session) => new(session.Id, session.Status, session.Score, session.Reason, session.SubmittedAtUtc);
}
