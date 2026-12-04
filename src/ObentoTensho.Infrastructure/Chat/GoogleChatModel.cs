using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ObentoTensho.Core.Chat.Abstractions;
using ObentoTensho.Core.Chat.Domain;

namespace ObentoTensho.Infrastructure.Chat;

// docs/srs/24 §8, D-40: nhà cung cấp Google AI Studio (API generateContent). Khóa gửi bằng header x-goog-api-key,
// không để trong URL vì log HttpClient ghi URL. Tên mô hình chỉ đặt qua cấu hình bí mật (Chat:Model).
// Lỗi HTTP ⇒ ghi log mã lỗi (không ghi nội dung câu hỏi) và trả null; GuardedChatModel lo thời gian chờ và ngoại lệ.
public sealed partial class GoogleChatModel(IHttpClientFactory httpClients, IOptions<ChatOptions> options, TimeProvider timeProvider, ILogger<GoogleChatModel> logger) : IChatModel
{
    public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);
    public const string HttpClientName = "chat-google";
    public const int MaxOutputTokens = 600;

    public async Task<ChatModelReply?> CompleteAsync(ChatPrompt prompt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        var payload = GoogleChatPayload.Request(prompt, MaxOutputTokens);
        using var response = await SendWithRetryAsync(payload, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            LogFailed(logger, (int)response.StatusCode, GoogleChatPayload.ErrorStatus(await response.Content.ReadAsStringAsync(cancellationToken)));
            return null;
        }

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var reply = GoogleChatPayload.Reply(body);
        if (reply is null)
        {
            LogEmpty(logger, GoogleChatPayload.FinishReason(body));
        }

        // Đo chi phí: chỉ số token, không ghi nội dung
        var (input, output, total) = (GoogleChatPayload.Tokens(body, "promptTokenCount"), GoogleChatPayload.Tokens(body, "candidatesTokenCount"), GoogleChatPayload.Tokens(body, "totalTokenCount"));
        LogUsage(logger, input, output, total);

        return reply;
    }

    // Gói miễn phí hay báo 500/503 quá tải tạm thời ⇒ thử lại một lần sau RetryDelay. 429 (hết hạn mức) không thử lại.
    private async Task<HttpResponseMessage> SendWithRetryAsync(JsonObject payload, CancellationToken cancellationToken)
    {
        var response = await SendAsync(payload, cancellationToken);
        if (response.StatusCode is not (HttpStatusCode.ServiceUnavailable or HttpStatusCode.InternalServerError))
        {
            return response;
        }

        LogRetry(logger, (int)response.StatusCode);
        response.Dispose();
        await Task.Delay(RetryDelay, timeProvider, cancellationToken);
        return await SendAsync(payload, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(JsonObject payload, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var request = new HttpRequestMessage(HttpMethod.Post, $"models/{Uri.EscapeDataString(settings.Model ?? string.Empty)}:generateContent")
        {
            Content = JsonContent.Create(payload),
        };
        request.Headers.Add("x-goog-api-key", settings.ApiKey);
        return await httpClients.CreateClient(HttpClientName).SendAsync(request, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Trợ lý chat: Google trả HTTP {Status}, thử lại một lần.")]
    private static partial void LogRetry(ILogger logger, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trợ lý chat: Google trả HTTP {Status} ({ErrorStatus}).")]
    private static partial void LogFailed(ILogger logger, int status, string? errorStatus);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trợ lý chat: Google không trả nội dung (finishReason {FinishReason}).")]
    private static partial void LogEmpty(ILogger logger, string? finishReason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Trợ lý chat: token vào {PromptTokens}, ra {OutputTokens}, tổng {TotalTokens}.")]
    private static partial void LogUsage(ILogger logger, int promptTokens, int outputTokens, int totalTokens);
}
