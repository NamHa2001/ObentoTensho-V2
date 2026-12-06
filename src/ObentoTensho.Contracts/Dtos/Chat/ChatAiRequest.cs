namespace ObentoTensho.Contracts.Dtos.Chat;

/// <summary>Bật hoặc tắt AI trả lời riêng cuộc chat này (docs/srs/24 FR-BOT-08).</summary>
public sealed record ChatAiRequest(bool Enabled);
