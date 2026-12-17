using ObentoTensho.Contracts.Dtos.Gaming;
using ObentoTensho.Contracts.Errors;
using ObentoTensho.Core.Audit.Abstractions;
using ObentoTensho.Core.Audit.Domain;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Gaming.Abstractions;
using ObentoTensho.Core.Gaming.Domain;
using ObentoTensho.Core.Time;

namespace ObentoTensho.Core.Gaming.Services;

// BR-GAM-10: khách tự đặt biệt danh; đặt lần đầu lúc nào cũng được, sau đó đổi tối đa 30 ngày một lần
public sealed class NicknameService(ITicketRepository users, IAuditTrail audit, IUnitOfWork unitOfWork, IClock clock)
{
    private const string Field = "nickname";
    private const string Entity = "customer";

    public async Task<Result<NicknameDto>> GetAsync(Guid userId, CancellationToken cancellationToken) =>
        await users.FindUserAsync(userId, cancellationToken) is { IsDeleted: false } user
            ? Result.Success(ToDto(user.Nickname, user.NicknameChangedAtUtc, clock.UtcNow))
            : Result.Failure<NicknameDto>(ErrorCodes.NotFound);

    public async Task<Result<NicknameDto>> SetAsync(Guid userId, SetNicknameRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var nickname = NicknameRules.Normalize(request.Nickname ?? string.Empty);
        if (Check(nickname) is { } fieldError)
        {
            return Result.Failure<NicknameDto>(ErrorCodes.ValidationFailed, new Dictionary<string, string[]>(StringComparer.Ordinal) { [Field] = [fieldError] });
        }

        try
        {
            return await unitOfWork.TryInTransactionAsync(ct => ApplyAsync(userId, nickname, ct), cancellationToken);
        }
        catch (DuplicateKeyException)
        {
            // Người khác vừa lấy đúng biệt danh này giữa lúc kiểm và lúc lưu
            return Result.Failure<NicknameDto>(ErrorCodes.NicknameTaken);
        }
    }

    private async Task<Result<NicknameDto>> ApplyAsync(Guid userId, string nickname, CancellationToken cancellationToken)
    {
        if (await users.LockUserAsync(userId, cancellationToken) is not { IsDeleted: false } user)
        {
            return Result.Failure<NicknameDto>(ErrorCodes.NotFound);
        }

        // Gửi lại đúng tên đang dùng: không tính là đổi
        var now = clock.UtcNow;
        if (string.Equals(user.Nickname, nickname, StringComparison.Ordinal))
        {
            return Result.Success(ToDto(user.Nickname, user.NicknameChangedAtUtc, now));
        }

        if (user.Nickname is not null && user.NicknameChangedAtUtc is { } changed && changed + NicknameRules.ChangeInterval > now)
        {
            return Result.Failure<NicknameDto>(ErrorCodes.NicknameLocked);
        }

        if (await users.NicknameTakenAsync(nickname, userId, cancellationToken))
        {
            return Result.Failure<NicknameDto>(ErrorCodes.NicknameTaken);
        }

        var before = user.Nickname;
        user.Nickname = nickname;
        user.NicknameChangedAtUtc = now;
        user.UpdatedAtUtc = now;
        audit.Record(new AuditEntry($"customers.{Entity}.nickname_changed", Entity, userId.ToString(), Before: new { nickname = before }, After: new { nickname }));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(ToDto(nickname, now, now));
    }

    private static string? Check(string nickname) => nickname.Length switch
    {
        0 => FieldErrorCodes.Required,
        < NicknameRules.MinLength => FieldErrorCodes.TooShort,
        > NicknameRules.MaxLength => FieldErrorCodes.TooLong,
        _ when !NicknameRules.HasValidFormat(nickname) => FieldErrorCodes.InvalidFormat,
        _ when NicknameRules.IsBanned(nickname) => FieldErrorCodes.NotAllowed,
        _ => null,
    };

    // Hết 30 ngày (hoặc chưa đặt) thì đổi được ngay: NextChangeAtUtc = null
    private static NicknameDto ToDto(string? nickname, DateTime? changedAtUtc, DateTime nowUtc) =>
        new(nickname, nickname is not null && changedAtUtc + NicknameRules.ChangeInterval is { } next && next > nowUtc ? next : null);
}
