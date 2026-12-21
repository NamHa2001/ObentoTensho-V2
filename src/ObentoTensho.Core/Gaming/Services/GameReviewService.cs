using System.Globalization;
using ObentoTensho.Contracts.Dtos;
using ObentoTensho.Contracts.Dtos.Gaming;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Audit.Abstractions;
using ObentoTensho.Core.Audit.Domain;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Gaming.Abstractions;
using ObentoTensho.Core.Gaming.Domain;

namespace ObentoTensho.Core.Gaming.Services;

// docs/srs/21 BR-GAM-06, §5.6: quán xem các ván bị gắn cờ (nộp quá nhanh so với thời lượng ván) rồi cho tính điểm hoặc loại.
// Chỉ ván đang Flagged mới duyệt được; cho tính điểm thì ghi lên bảng xếp hạng như lúc khách nộp
public sealed class GameReviewService(
    IGameSessionRepository sessions,
    ITicketRepository tickets,
    GameLeaderboardService leaderboard,
    IAuditTrail audit,
    IUnitOfWork unitOfWork)
{
    public const int MaxPageSize = 100;
    private const string Entity = "game_session";

    public async Task<PagedResponse<AdminGameSessionDto>> ListAsync(GameSessionStatus? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var (items, total) = await sessions.ListAsync(status ?? GameSessionStatus.Flagged, page, pageSize, cancellationToken);
        var names = await sessions.UserNamesAsync(items.Select(s => s.UserId).Distinct().ToArray(), cancellationToken);
        var dtos = items.Select(s =>
        {
            var name = names.TryGetValue(s.UserId, out var n) ? n : default;
            return new AdminGameSessionDto(
                s.Id, s.UserId, name.FullName, name.Nickname, s.Status, s.Score, s.ClaimedScore, s.Ticks, s.Reason, s.StartedAtUtc, s.SubmittedAtUtc,
                s.SubmittedAtUtc is { } at ? Math.Round((at - s.StartedAtUtc).TotalSeconds, 1) : null);
        }).ToArray();
        return new PagedResponse<AdminGameSessionDto>(dtos, new PageMeta(page, pageSize, total));
    }

    public async Task<Result<GameResultDto>> ApproveAsync(Guid id, CancellationToken cancellationToken)
    {
        var reviewed = await ReviewAsync(id, GameSessionStatus.Accepted, "game_session.approved", cancellationToken);
        if (reviewed.IsSuccess && reviewed.Value is { Score: { } score, SubmittedAtUtc: { } at } session)
        {
            await leaderboard.RecordAsync(SushiCatch.Key, session.UserId, score, at, cancellationToken);
        }

        return reviewed.IsSuccess ? Result.Success(ToDto(reviewed.Value)) : Result.Failure<GameResultDto>(reviewed.ErrorCode!);
    }

    public async Task<Result<GameResultDto>> RejectAsync(Guid id, CancellationToken cancellationToken)
    {
        var reviewed = await ReviewAsync(id, GameSessionStatus.Rejected, "game_session.rejected", cancellationToken);
        return reviewed.IsSuccess ? Result.Success(ToDto(reviewed.Value)) : Result.Failure<GameResultDto>(reviewed.ErrorCode!);
    }

    private Task<Result<GameSession>> ReviewAsync(Guid id, GameSessionStatus to, string action, CancellationToken cancellationToken) =>
        unitOfWork.TryInTransactionAsync(async ct =>
        {
            // Khóa hàng khách trước rồi mới đọc ván: hai người duyệt cùng lúc chạy tuần tự, người sau thấy trạng thái mới
            if (await sessions.OwnerAsync(id, ct) is not { } userId
                || await tickets.LockUserAsync(userId, ct) is null
                || await sessions.FindAsync(id, ct) is not { } session)
            {
                return Result.Failure<GameSession>(ErrorCodes.NotFound);
            }

            if (session.Status != GameSessionStatus.Flagged)
            {
                return Result.Failure<GameSession>(ErrorCodes.InvalidTransition);
            }

            session.Status = to;
            audit.Record(new AuditEntry(action, Entity, session.Id.ToString("D", CultureInfo.InvariantCulture), new { Status = GameSessionStatus.Flagged }, new { Status = to, session.UserId, session.Score, session.Reason }));
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success(session);
        }, cancellationToken);

    private static GameResultDto ToDto(GameSession session) => new(session.Id, session.Status, session.Score, session.Reason, session.SubmittedAtUtc);
}
