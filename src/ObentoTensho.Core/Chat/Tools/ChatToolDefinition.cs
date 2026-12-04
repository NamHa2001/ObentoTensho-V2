namespace ObentoTensho.Core.Chat.Tools;

// ParametersSchema: JSON Schema của đối số, gửi nguyên văn cho nhà cung cấp AI
public sealed record ChatToolDefinition(string Name, string Description, string ParametersSchema);
