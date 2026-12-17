using Microsoft.AspNetCore.Mvc;
using ObentoTensho.Api.Http;
using ObentoTensho.Contracts.Dtos.Gaming;
using ObentoTensho.Core.Gaming.Services;

namespace ObentoTensho.Api.Controllers.Public;

// docs/srs/21 §5.1, §10: thành viên xem vé chơi, lịch sử, điểm danh nhận vé mỗi ngày; đặt biệt danh cho bảng xếp hạng
[ApiController]
[Route("api/v1/account")]
[RequireCustomer]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountTicketsController(TicketService tickets, NicknameService nicknames) : ControllerBase
{
    [HttpGet("tickets")]
    public async Task<IActionResult> Summary(CancellationToken cancellationToken) =>
        this.DataOrProblem(await tickets.SummaryAsync(CustomerId(), cancellationToken));

    [HttpGet("tickets/history")]
    public async Task<IActionResult> History([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await tickets.HistoryAsync(CustomerId(), page, pageSize, cancellationToken));

    [HttpPost("tickets/daily")]
    public async Task<IActionResult> ClaimDaily(CancellationToken cancellationToken) =>
        this.DataOrProblem(await tickets.ClaimDailyAsync(CustomerId(), cancellationToken));

    [HttpGet("nickname")]
    public async Task<IActionResult> Nickname(CancellationToken cancellationToken) =>
        this.DataOrProblem(await nicknames.GetAsync(CustomerId(), cancellationToken));

    [HttpPut("nickname")]
    public async Task<IActionResult> SetNickname([FromBody] SetNicknameRequest request, CancellationToken cancellationToken) =>
        this.DataOrProblem(await nicknames.SetAsync(CustomerId(), request, cancellationToken));

    private Guid CustomerId() => User.CustomerId() ?? throw new InvalidOperationException("Thiếu định danh khách sau khi xác thực.");
}
