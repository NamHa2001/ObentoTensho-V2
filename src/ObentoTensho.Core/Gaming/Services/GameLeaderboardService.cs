using ObentoTensho.Contracts.Dtos.Gaming;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Gaming.Abstractions;
using ObentoTensho.Core.Gaming.Domain;
using ObentoTensho.Core.Media.Abstractions;
using ObentoTensho.Core.Media.Domain;
using ObentoTensho.Core.Media.Services;
using ObentoTensho.Core.Time;

namespace ObentoTensho.Core.Gaming.Services;

// docs/srs/21 §5.3, §8: bảng xếp hạng theo mùa. Đọc Redis trước; chưa dựng/không có Redis thì tính từ lượt Accepted trong SQL
// và dựng lại cache. Điểm mỗi người = điểm cao nhất trong mùa, bằng điểm thì ai đạt sớm hơn xếp trên (BR-GAM-08)
public sealed class GameLeaderboardService(
    IGameSessionRepository sessions,
    ILeaderboardCache cache,
    IImageRepository images,
    ImageMapper imageMapper,
    GameSettings settings,
    IClock clock)
{
    public const int DefaultTop = 100;
    public const string CurrentSeason = "current";
    public const string PreviousSeason = "previous";

    // Giữ bảng mùa cũ trong Redis thêm một thời gian để xem lại mùa trước
    private static readonly TimeSpan Retention = TimeSpan.FromDays(40);

    public async Task<Result<LeaderboardDto>> GetAsync(string gameKey, string? season, int top, Guid? viewerId, CancellationToken cancellationToken)
    {
        if (!string.Equals(gameKey, SushiCatch.Key, StringComparison.Ordinal))
        {
            return Result.Failure<LeaderboardDto>(ErrorCodes.NotFound);
        }

        if (season is not (null or CurrentSeason or PreviousSeason))
        {
            return Result.Failure<LeaderboardDto>(ErrorCodes.ValidationFailed, new Dictionary<string, string[]>(StringComparer.Ordinal) { ["season"] = [FieldErrorCodes.InvalidFormat] });
        }

        if (!settings.Enabled)
        {
            return Result.Failure<LeaderboardDto>(ErrorCodes.GameDisabled);
        }

        top = Math.Clamp(top, 1, DefaultTop);
        var period = settings.LeaderboardPeriod;
        var current = LeaderboardSeason.Containing(period, clock.TodayLocal);
        var chosen = string.Equals(season, PreviousSeason, StringComparison.Ordinal) ? current.Previous(period) : current;
        var snapshot = await SnapshotAsync(gameKey, chosen, top, viewerId, cancellationToken);
        return Result.Success(await ToDtoAsync(gameKey, period, chosen, snapshot, viewerId, cancellationToken));
    }

    // Gọi sau khi lượt Accepted đã commit
    public Task RecordAsync(string gameKey, Guid userId, int score, DateTime achievedAtUtc, CancellationToken cancellationToken)
    {
        var season = LeaderboardSeason.Containing(settings.LeaderboardPeriod, DateOnly.FromDateTime(clock.ToLocal(achievedAtUtc)));
        var composite = LeaderboardScore.Composite(score, achievedAtUtc, StartUtc(season));
        return cache.RecordAsync(CacheKey(gameKey, season), userId, composite, cancellationToken);
    }

    public static string CacheKey(string gameKey, LeaderboardSeason season) => $"lb:{gameKey}:{season.Key}";

    private async Task<LeaderboardSnapshot> SnapshotAsync(string gameKey, LeaderboardSeason season, int top, Guid? viewerId, CancellationToken cancellationToken)
    {
        var key = CacheKey(gameKey, season);
        if (await cache.ReadAsync(key, top, viewerId, cancellationToken) is { } cached)
        {
            return cached;
        }

        var start = StartUtc(season);
        var end = clock.ToUtc(season.EndLocal, TimeOnly.MinValue);
        var best = await sessions.BestScoresAsync(gameKey, start, end, cancellationToken);
        var standings = best
            .Select(b => (b.UserId, Composite: LeaderboardScore.Composite(b.Score, b.AchievedAtUtc, start)))
            .OrderByDescending(b => b.Composite)
            .ThenByDescending(b => LeaderboardScore.Member(b.UserId), StringComparer.Ordinal)
            .Select((b, i) => new LeaderboardStanding(i + 1, b.UserId, b.Composite))
            .ToList();
        await cache.ReplaceAsync(key, standings, end + Retention, cancellationToken);
        return new LeaderboardSnapshot(standings.Take(top).ToList(), standings.Count, standings.FirstOrDefault(s => s.UserId == viewerId));
    }

    private async Task<LeaderboardDto> ToDtoAsync(string gameKey, string period, LeaderboardSeason season, LeaderboardSnapshot snapshot, Guid? viewerId, CancellationToken cancellationToken)
    {
        var ids = snapshot.Top.Select(s => s.UserId).Append(snapshot.Me?.UserId ?? Guid.Empty).Where(id => id != Guid.Empty).ToHashSet();
        var players = (await sessions.PlayersAsync(ids, cancellationToken)).ToDictionary(p => p.UserId);
        var avatarIds = players.Values.Select(p => p.AvatarImageId).OfType<Guid>().ToArray();
        var avatars = avatarIds.Length == 0 ? new Dictionary<Guid, StoredImage>() : await images.LoadAsync(avatarIds, cancellationToken);

        LeaderboardEntryDto? Entry(LeaderboardStanding standing)
        {
            // BR-GAM-09: tài khoản bị khóa/xóa không hiện trên bảng
            if (!players.TryGetValue(standing.UserId, out var player) || !player.Visible)
            {
                return null;
            }

            var avatar = player.AvatarImageId is { } id && avatars.TryGetValue(id, out var image) ? imageMapper.ToDto(image) : null;
            return new LeaderboardEntryDto(standing.Rank, player.Nickname, avatar, LeaderboardScore.Score(standing.Composite), standing.UserId == viewerId);
        }

        return new LeaderboardDto(
            gameKey,
            period,
            season.Key,
            StartUtc(season),
            clock.ToUtc(season.EndLocal, TimeOnly.MinValue),
            snapshot.Players,
            snapshot.Top.Select(Entry).OfType<LeaderboardEntryDto>().ToList(),
            snapshot.Me is { } me ? Entry(me) : null);
    }

    private DateTime StartUtc(LeaderboardSeason season) => clock.ToUtc(season.StartLocal, TimeOnly.MinValue);
}
