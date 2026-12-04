using System.Text.Json;

namespace ObentoTensho.Core.Chat.Domain;

// Mô hình yêu cầu chạy một công cụ. ProviderState: dữ liệu riêng của nhà cung cấp phải gửi lại nguyên văn ở lượt sau (ví dụ chữ ký suy nghĩ)
public sealed record ChatToolCall(string Name, JsonElement Arguments, string? Id = null, string? ProviderState = null);
