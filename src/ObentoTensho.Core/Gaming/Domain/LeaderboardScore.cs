namespace ObentoTensho.Core.Gaming.Domain;

// docs/srs/21 §8: điểm tổng hợp = điểm × 10⁷ + (10⁷ − 1 − số giây từ đầu mùa) — bằng điểm thì ai đạt sớm hơn xếp trên
// (BR-GAM-08). Mùa dài nhất 31 ngày < 10⁷ giây; điểm một ván dưới 10⁸ nên tổng < 2⁵³, double không mất chính xác.
// Cùng giây cùng điểm: so mã người chơi (chuỗi "N") giảm dần, đúng thứ tự ZREVRANGE của Redis
public static class LeaderboardScore
{
    private const double Scale = 10_000_000;

    public static double Composite(int score, DateTime achievedAtUtc, DateTime seasonStartUtc) =>
        (score * Scale) + (Scale - 1 - Math.Floor((achievedAtUtc - seasonStartUtc).TotalSeconds));

    public static int Score(double composite) => (int)Math.Floor(composite / Scale);

    public static string Member(Guid userId) => userId.ToString("N");
}
