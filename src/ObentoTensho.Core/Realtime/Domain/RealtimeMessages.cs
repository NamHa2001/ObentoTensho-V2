using ObentoTensho.Contracts.Dtos.Chat;
using ObentoTensho.Contracts.Enums;
using ObentoTensho.Contracts.Realtime;
using ObentoTensho.Core.Content.Domain;
using ObentoTensho.Core.Orders.Domain;
using ObentoTensho.Core.Reservations.Domain;
using ObentoTensho.Core.Tables.Domain;

namespace ObentoTensho.Core.Realtime.Domain;

// RT-01..04: ai nhận sự kiện nào
public static class RealtimeMessages
{
    public static RealtimeMessage ReservationCreated(Reservation reservation) =>
        new(RealtimeEventNames.ReservationCreated, RealtimeGroups.StaffWith(StaffCapability.Reservations), Payload(reservation));

    public static RealtimeMessage ReservationChanged(Reservation reservation) =>
        new(RealtimeEventNames.ReservationStatusChanged, RealtimeGroups.StaffWith(StaffCapability.Reservations), Payload(reservation));

    public static RealtimeMessage Availability(Reservation reservation) =>
        new(RealtimeEventNames.SlotAvailabilityChanged, [RealtimeGroups.Availability(reservation.ReservedDate)], new AvailabilityChange(reservation.ReservedDate, reservation.SlotId));

    public static RealtimeMessage OrderCreated(Order order) =>
        new(RealtimeEventNames.OrderCreated, RealtimeGroups.StaffWith(StaffCapability.OrdersView), Payload(order));

    // Nhân viên và khách đang xem đơn đó
    public static RealtimeMessage OrderChanged(Order order) =>
        new(RealtimeEventNames.OrderStatusChanged, [.. RealtimeGroups.StaffWith(StaffCapability.OrdersView), RealtimeGroups.Order(order.Id)], Payload(order));

    public static RealtimeMessage ContactCreated(ContactMessage message) =>
        new(RealtimeEventNames.ContactCreated, RealtimeGroups.StaffWith(StaffCapability.Feedback), new ContactEventDto(message.Id));

    // docs/srs/24 §16: khách vừa gửi tin trong cuộc chat
    public static RealtimeMessage ChatMessage(Guid conversationId) =>
        new(RealtimeEventNames.ChatMessage, RealtimeGroups.StaffWith(StaffCapability.ChatSupport), new ChatEventDto(conversationId));

    // docs/srs/24 FR-BOT-06: khách để lại SĐT nhờ quán gọi lại
    public static RealtimeMessage ChatCallback(Guid conversationId) =>
        new(RealtimeEventNames.ChatCallback, RealtimeGroups.StaffWith(StaffCapability.ChatSupport), new ChatEventDto(conversationId));

    // Nhân viên trả lời, bật/tắt AI, đã xem, đã gọi lại: màn hình nhân viên khác tải lại, không báo chuông
    public static RealtimeMessage ChatUpdated(Guid conversationId) =>
        new(RealtimeEventNames.ChatUpdated, RealtimeGroups.StaffWith(StaffCapability.ChatSupport), new ChatEventDto(conversationId));

    // FR-BOT-07, 08: khung chat khách đang mở cuộc này nhận thẳng tin nhân viên, không phải đọc lại cả cuộc (§17 R1)
    public static RealtimeMessage ChatToVisitor(Guid conversationId, bool aiEnabled, ChatMessageDto? message) =>
        new(RealtimeEventNames.ChatUpdated, [RealtimeGroups.Chat(conversationId)], new ChatVisitorEventDto(conversationId, aiEnabled, message));

    // RT-05: người xem sơ đồ bàn
    public static RealtimeMessage TableChanged(DiningTable table) =>
        new(RealtimeEventNames.TableStatusChanged, RealtimeGroups.StaffWith(StaffCapability.TablesView), new TableEventDto(table.Id, table.CurrentStatus));

    private static ReservationEventDto Payload(Reservation reservation) =>
        new(reservation.Id, reservation.ReservationCode, reservation.Status, reservation.SlotId);

    private static OrderEventDto Payload(Order order) =>
        new(order.Id, order.OrderCode, order.Status, order.PaymentStatus);
}
