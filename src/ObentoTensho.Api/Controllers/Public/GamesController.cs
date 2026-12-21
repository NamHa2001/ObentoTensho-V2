using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ObentoTensho.Api.Configuration;
using ObentoTensho.Api.Http;
using ObentoTensho.Contracts.Dtos.Gaming;
using ObentoTensho.Core.Gaming.Services;

namespace ObentoTensho.Api.Controllers.Public;

// docs/srs/21 §5.2, §5.3, §10: bảng xếp hạng công khai; thành viên mở lượt chơi (trừ 1 vé) và nộp điểm để máy chủ phát lại, chấm
[ApiController]
[Route("api/v1/games")]
[RequireCustomer]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class GamesController(GameSessionService sessions, GameLeaderboardService leaderboard) : ControllerBase
{
    // docs/srs/21 §5.3: ai cũng xem được; đã đăng nhập thì kèm hạng của mình
    [HttpGet("{gameKey}/leaderboard")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitConfiguration.LookupPolicy)]
    public async Task<IActionResult> Leaderboard(
        string gameKey,
        [FromQuery] string? season = null,
        [FromQuery] int top = GameLeaderboardService.DefaultTop,
        CancellationToken cancellationToken = default) =>
        this.DataOrProblem(await leaderboard.GetAsync(gameKey, season, top, User.CustomerId(), cancellationToken));

    [HttpPost("{gameKey}/sessions")]
    public async Task<IActionResult> Start(string gameKey, CancellationToken cancellationToken) =>
        this.DataOrProblem(await sessions.StartAsync(CustomerId(), gameKey, cancellationToken));

    [HttpPost("sessions/{id:guid}/submit")]
    public async Task<IActionResult> Submit(
        Guid id,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] SubmitGameRequest request,
        CancellationToken cancellationToken) =>
        this.DataOrProblem(await sessions.SubmitAsync(CustomerId(), id, idempotencyKey, request, cancellationToken));

    private Guid CustomerId() => User.CustomerId() ?? throw new InvalidOperationException("Thiếu định danh khách sau khi xác thực.");
}
