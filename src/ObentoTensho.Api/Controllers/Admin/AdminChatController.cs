using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using ObentoTensho.Api.Configuration;
using ObentoTensho.Api.Http;
using ObentoTensho.Contracts.Dtos.Chat;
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
        [FromQuery] ChatConversationStatus? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await chats.ListAsync(unreadOnly, status, page, pageSize, cancellationToken));

    [HttpGet("summary")]
    public async Task<IActionResult> Summary(CancellationToken cancellationToken) =>
        this.Data(await chats.SummaryAsync(cancellationToken));

    [HttpGet("conversations/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        this.DataOrProblem(await chats.GetAsync(id, cancellationToken));

    [HttpPost("conversations/{id:guid}/read")]
    public async Task<IActionResult> Read(Guid id, CancellationToken cancellationToken) =>
        this.NoContentOrProblem(await chats.MarkReadAsync(id, cancellationToken));

    [HttpPost("conversations/{id:guid}/messages")]
    public async Task<IActionResult> Send(Guid id, ChatStaffMessageRequest request, CancellationToken cancellationToken) =>
        this.DataOrProblem(await chats.SendAsync(id, User.StaffId(), request, cancellationToken));

    [HttpPut("conversations/{id:guid}/ai")]
    public async Task<IActionResult> Ai(Guid id, ChatAiRequest request, CancellationToken cancellationToken) =>
        this.DataOrProblem(await chats.SetAiAsync(id, request.Enabled, cancellationToken));

    [HttpPost("conversations/{id:guid}/callback-done")]
    public async Task<IActionResult> CallbackDone(Guid id, CancellationToken cancellationToken) =>
        this.DataOrProblem(await chats.MarkCallbackDoneAsync(id, User.StaffId(), cancellationToken));
}
