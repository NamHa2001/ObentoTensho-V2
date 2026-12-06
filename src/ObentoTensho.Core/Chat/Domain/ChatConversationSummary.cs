using ObentoTensho.Contracts.Enums;

namespace ObentoTensho.Core.Chat.Domain;

// Dòng danh sách Chat trong admin, đọc một lần từ CSDL (tin cuối, số tin, tên khách đã đăng nhập)
public sealed record ChatConversationSummary(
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
