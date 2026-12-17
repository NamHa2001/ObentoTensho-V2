namespace ObentoTensho.Contracts.Enums;

// docs/srs/08 §9: loại dòng sổ cái vé chơi; giá trị số khớp cột Type (tinyint)
public enum TicketTransactionType : byte
{
    DailyLogin = 0,
    Order = 1,
    CheckIn = 2,
    Referral = 3,
    Share = 4,
    Admin = 5,
    Spend = 6,
    Expired = 7,
    Revoke = 8,
    Refund = 9
}
