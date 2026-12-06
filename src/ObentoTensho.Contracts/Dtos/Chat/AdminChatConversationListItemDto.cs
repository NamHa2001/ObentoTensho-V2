using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Contracts.Dtos.Chat;

/// <summary>
/// Một dòng ở danh sách Chat trong admin. <c>CustomerName</c> có khi khách đã đăng nhập; <c>StaffUnread</c> = số tin khách
/// chưa được nhân viên mở xem.
/// </summary>
public sealed record AdminChatConversationListItemDto(
    Guid Id,
    DateTime CreatedAtUtc,
    DateTime LastMessageAtUtc,
    ChatConversationStatus Status,
    bool AiEnabled,
    int StaffUnread,
    int MessageCount,
    string? LastMessage,
    ChatSender? LastSender,
    string? CustomerName,
    string? CallbackName,
    string? CallbackPhone,
    DateTime? CallbackRequestedAtUtc);
