using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using ObentoTensho.Api.Configuration;
using ObentoTensho.Api.Http;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Chat.Services;

namespace ObentoTensho.Api.Controllers.Admin;

// docs/srs/24 §16 FR-BOT-05: xem hội thoại khách với trợ lý
[ApiController]
[Route("api/v1/admin/chat")]
[EnableCors(AuthConfiguration.AdminCorsPolicy)]
[RequireCapability(StaffCapability.ChatSupport)]
public sealed class AdminChatController(ChatAdminService chats) : ControllerBase
{
    [HttpGet("conversations")]
    public async Task<IActionResult> List(
        [FromQuery] bool unreadOnly = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await chats.ListAsync(unreadOnly, page, pageSize, cancellationToken));

    [HttpGet("conversations/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        this.DataOrProblem(await chats.GetAsync(id, cancellationToken));
}
