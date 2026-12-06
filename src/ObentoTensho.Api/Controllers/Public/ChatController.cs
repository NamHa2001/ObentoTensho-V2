using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ObentoTensho.Api.Configuration;
using ObentoTensho.Api.Http;
using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Core.Chat.Services;

namespace ObentoTensho.Api.Controllers.Public;

// docs/srs/24 FR-BOT-01, FR-BOT-04: chatbot trang khách; tắt (chat.mode = off) thì trả 404 như không tồn tại
[ApiController]
[Route("api/v1/chat")]
[AllowAnonymous]
public sealed class ChatController(ChatService chat) : ControllerBase
{
    [HttpPost("messages")]
    [EnableRateLimiting(RateLimitConfiguration.ChatPolicy)]
    public async Task<IActionResult> Ask(ChatMessageRequest request, CancellationToken cancellationToken) =>
        this.DataOrProblem(await chat.AskAsync(request, User.CustomerId(), cancellationToken));

    // docs/srs/24 FR-BOT-06: khách để lại tên, SĐT để quán gọi lại; chống spam như form liên hệ
    [HttpPost("callback")]
    [EnableRateLimiting(RateLimitConfiguration.ContactPolicy)]
    [ServiceFilter<TurnstileFilter>]
    public async Task<IActionResult> Callback(ChatCallbackRequest request, CancellationToken cancellationToken) =>
        this.DataOrProblem(await chat.RequestCallbackAsync(request, User.CustomerId(), cancellationToken));

    // docs/srs/24 D-48: mở lại khung chat thì tải tiếp cuộc cũ; mã sai trả 404 như không có cuộc
    [HttpPost("conversation")]
    [EnableRateLimiting(RateLimitConfiguration.ChatReadPolicy)]
    public async Task<IActionResult> Conversation(ChatConversationRequest request, CancellationToken cancellationToken) =>
        this.DataOrProblem(await chat.GetConversationAsync(request.ConversationId, request.Token, cancellationToken));
}
