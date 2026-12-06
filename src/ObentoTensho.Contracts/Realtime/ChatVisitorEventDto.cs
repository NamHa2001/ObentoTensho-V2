using ObentoTensho.Contracts.Dtos.Chat;

namespace ObentoTensho.Contracts.Realtime;

// docs/srs/24 §17: sự kiện tới khung chat khách. Message: tin nhân viên vừa gửi (null khi chỉ bật/tắt AI), không kèm tên nhân viên (D-50)
public sealed record ChatVisitorEventDto(Guid ConversationId, bool AiEnabled, ChatMessageDto? Message);
