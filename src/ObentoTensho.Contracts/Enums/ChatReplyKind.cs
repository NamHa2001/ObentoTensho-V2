namespace ObentoTensho.Contracts.Enums;

// docs/srs/24 §5: Answer = trợ lý trả lời; Fallback = trợ lý nghỉ/lỗi, kèm cách liên hệ quán; TurnLimit = hết lượt, mời mở hội thoại mới;
// CallbackOffer = trả lời kèm mời khách để lại tên, SĐT (§16 FR-BOT-06), khung chat hiện form;
// StaffHandling = nhân viên đang trả lời cuộc này (AI tắt, FR-BOT-08): tin khách đã lưu, không có câu trả lời tự động
public enum ChatReplyKind
{
    Answer,
    Fallback,
    TurnLimit,
    CallbackOffer,
    StaffHandling
}
