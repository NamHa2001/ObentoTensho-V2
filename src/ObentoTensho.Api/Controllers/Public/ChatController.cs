using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ObentoTensho.Api.Configuration;
using ObentoTensho.Api.Http;
using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Core.Chat.Services;

namespace ObentoTensho.Api.Controllers.Public;

// docs/srs/24 FR-BOT-01: chatbot trang khách; tắt (chat.mode = off) thì trả 404 như không tồn tại
[ApiController]
[Route("api/v1/chat")]
[AllowAnonymous]
public sealed class ChatController(ChatService chat) : ControllerBase
{
    [HttpPost("messages")]
    [EnableRateLimiting(RateLimitConfiguration.ChatPolicy)]
    public async Task<IActionResult> Ask(ChatMessageRequest request, CancellationToken cancellationToken) =>
        this.DataOrProblem(await chat.AskAsync(request, cancellationToken));
}
