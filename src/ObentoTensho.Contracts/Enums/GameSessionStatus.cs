namespace ObentoTensho.Contracts.Enums;

// docs/srs/21 §5.2: trạng thái một lượt chơi; giá trị số khớp cột Status (tinyint)
public enum GameSessionStatus : byte
{
    Started = 0,
    Accepted = 1,
    Rejected = 2,
    Flagged = 3,
    Expired = 4
}
