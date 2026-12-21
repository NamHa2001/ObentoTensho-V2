using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using ObentoTensho.Api.Configuration;
using ObentoTensho.Api.Http;
using ObentoTensho.Contracts.Dtos.Gaming;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Gaming.Services;

namespace ObentoTensho.Api.Controllers.Admin;

// docs/srs/21 §5.6: quán xem vé của khách, tặng vé có lý do; duyệt các ván bị gắn cờ (BR-GAM-06)
[ApiController]
[Route("api/v1/admin")]
[EnableCors(AuthConfiguration.AdminCorsPolicy)]
[RequireCapability(StaffCapability.Games)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminGamesController(TicketService tickets, GameReviewService reviews) : ControllerBase
{
    [HttpGet("customers/{userId:guid}/tickets")]
    public async Task<IActionResult> Tickets(Guid userId, CancellationToken cancellationToken) =>
        this.DataOrProblem(await tickets.SummaryAsync(userId, cancellationToken));

    [HttpGet("customers/{userId:guid}/tickets/history")]
    public async Task<IActionResult> TicketHistory(Guid userId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await tickets.HistoryAsync(userId, page, pageSize, cancellationToken));

    [HttpPost("customers/{userId:guid}/tickets")]
    public async Task<IActionResult> Grant(Guid userId, GrantTicketsRequest request, CancellationToken cancellationToken) =>
        this.DataOrProblem(await tickets.GrantByStaffAsync(userId, request, cancellationToken));

    [HttpGet("games/sessions")]
    public async Task<IActionResult> Sessions([FromQuery] GameSessionStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        Ok(await reviews.ListAsync(status, page, pageSize, cancellationToken));

    [HttpPost("games/sessions/{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken) =>
        this.DataOrProblem(await reviews.ApproveAsync(id, cancellationToken));

    [HttpPost("games/sessions/{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, CancellationToken cancellationToken) =>
        this.DataOrProblem(await reviews.RejectAsync(id, cancellationToken));
}
