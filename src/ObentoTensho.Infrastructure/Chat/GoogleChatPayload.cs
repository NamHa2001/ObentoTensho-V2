using System.Text.Json;
using System.Text.Json.Nodes;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Chat.Tools;

namespace ObentoTensho.Infrastructure.Chat;

// Đổi qua lại giữa hội thoại của ChatService và JSON của API generateContent.
// Lượt trợ lý ⇒ role "model"; yêu cầu công cụ ⇒ functionCall (kèm thoughtSignature nếu Google đã gửi); kết quả ⇒ functionResponse.
public static class GoogleChatPayload
{
    private const double Temperature = 0.2;
    private static readonly JsonElement EmptyObject = JsonDocument.Parse("{}").RootElement.Clone();

    public static JsonObject Request(ChatPrompt prompt, int maxOutputTokens)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        var contents = new JsonArray();
        foreach (var turn in prompt.Turns)
        {
            var parts = Parts(turn);
            if (parts.Count > 0)
            {
                contents.Add(new JsonObject { ["role"] = turn.Role == ChatRole.Assistant ? "model" : "user", ["parts"] = parts });
            }
        }

        return new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = prompt.Instructions }) },
            ["contents"] = contents,
            ["tools"] = new JsonArray(new JsonObject { ["functionDeclarations"] = new JsonArray([.. prompt.Tools.Select(Declaration)]) }),
            ["generationConfig"] = new JsonObject { ["maxOutputTokens"] = maxOutputTokens, ["temperature"] = Temperature },
        };
    }

    // null ⇒ không có chữ cũng không có yêu cầu công cụ (bị chặn, hết token…)
    public static ChatModelReply? Reply(JsonElement body)
    {
        if (!body.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array || candidates.GetArrayLength() == 0
            || !candidates[0].TryGetProperty("content", out var content) || !content.TryGetProperty("parts", out var parts) || parts.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var text = new List<string>();
        var calls = new List<ChatToolCall>();
        foreach (var part in parts.EnumerateArray())
        {
            if (part.TryGetProperty("functionCall", out var call) && call.TryGetProperty("name", out var name))
            {
                calls.Add(new ChatToolCall(
                    name.GetString() ?? string.Empty,
                    call.TryGetProperty("args", out var args) && args.ValueKind == JsonValueKind.Object ? args.Clone() : EmptyObject,
                    String(call, "id"),
                    String(part, "thoughtSignature")));
            }
            else if (part.TryGetProperty("text", out var value) && !(part.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True))
            {
                text.Add(value.GetString() ?? string.Empty);
            }
        }

        var joined = string.Concat(text).Trim();
        return calls.Count == 0 && joined.Length == 0 ? null : new ChatModelReply(joined.Length == 0 ? null : joined, calls);
    }

    public static string? FinishReason(JsonElement body) =>
        body.TryGetProperty("candidates", out var c) && c.ValueKind == JsonValueKind.Array && c.GetArrayLength() > 0 ? String(c[0], "finishReason")
        : body.TryGetProperty("promptFeedback", out var feedback) ? String(feedback, "blockReason") : null;

    public static int Tokens(JsonElement body, string name) =>
        body.TryGetProperty("usageMetadata", out var usage) && usage.TryGetProperty(name, out var value) && value.TryGetInt32(out var count) ? count : 0;

    // Chỉ lấy mã trạng thái (ví dụ RESOURCE_EXHAUSTED), không ghi nội dung lỗi vào log
    public static string? ErrorStatus(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            return json.RootElement.TryGetProperty("error", out var error) ? String(error, "status") : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonArray Parts(ChatTurn turn)
    {
        var parts = new JsonArray();
        if (!string.IsNullOrWhiteSpace(turn.Text))
        {
            parts.Add(new JsonObject { ["text"] = turn.Text });
        }

        foreach (var call in turn.ToolCalls)
        {
            var functionCall = new JsonObject { ["name"] = call.Name, ["args"] = JsonNode.Parse(call.Arguments.ValueKind == JsonValueKind.Object ? call.Arguments.GetRawText() : "{}") };
            AddIfPresent(functionCall, "id", call.Id);
            var part = new JsonObject { ["functionCall"] = functionCall };
            AddIfPresent(part, "thoughtSignature", call.ProviderState);
            parts.Add(part);
        }

        foreach (var result in turn.ToolResults)
        {
            var functionResponse = new JsonObject { ["name"] = result.Name, ["response"] = JsonNode.Parse(result.Content) };
            AddIfPresent(functionResponse, "id", result.CallId);
            parts.Add(new JsonObject { ["functionResponse"] = functionResponse });
        }

        return parts;
    }

    // Công cụ không có đối số thì bỏ "parameters" (lược đồ object rỗng có thể bị từ chối)
    private static JsonObject Declaration(ChatToolDefinition tool)
    {
        var declaration = new JsonObject { ["name"] = tool.Name, ["description"] = tool.Description };
        var schema = JsonNode.Parse(tool.ParametersSchema)!.AsObject();
        if (schema["properties"] is JsonObject { Count: > 0 })
        {
            declaration["parameters"] = schema;
        }

        return declaration;
    }

    private static void AddIfPresent(JsonObject target, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            target[name] = value;
        }
    }

    private static string? String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
