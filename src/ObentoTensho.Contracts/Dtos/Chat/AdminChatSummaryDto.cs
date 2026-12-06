namespace ObentoTensho.Contracts.Dtos.Chat;

/// <summary>
/// Số trên icon chat ở thanh trên cùng admin. <c>NeedsAttention</c>: cuộc có tin khách chưa xem hoặc đang chờ gọi lại;
/// <c>CallbackRequested</c>: trong đó số cuộc chờ gọi lại.
/// </summary>
public sealed record AdminChatSummaryDto(int NeedsAttention, int CallbackRequested);
