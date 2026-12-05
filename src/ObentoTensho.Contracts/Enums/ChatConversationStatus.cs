namespace ObentoTensho.Contracts.Enums;

// docs/srs/24 §16.3: Open = đang trò chuyện; CallbackRequested = khách để lại SĐT chờ quán gọi; CallbackDone = đã gọi lại
public enum ChatConversationStatus : byte
{
    Open = 0,
    CallbackRequested = 1,
    CallbackDone = 2
}
