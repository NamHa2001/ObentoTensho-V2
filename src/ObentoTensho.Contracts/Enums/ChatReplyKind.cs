namespace ObentoTensho.Contracts.Enums;

// docs/srs/24 §5: Answer = trợ lý trả lời; Fallback = trợ lý nghỉ/lỗi, kèm cách liên hệ quán; TurnLimit = hết lượt, mời mở hội thoại mới
public enum ChatReplyKind
{
    Answer,
    Fallback,
    TurnLimit
}
