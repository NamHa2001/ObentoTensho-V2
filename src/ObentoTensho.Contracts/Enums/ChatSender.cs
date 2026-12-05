namespace ObentoTensho.Contracts.Enums;

// docs/srs/24 §16.3: ai viết tin trong cuộc chat
public enum ChatSender : byte
{
    Customer = 0,
    Assistant = 1,
    Staff = 2
}
