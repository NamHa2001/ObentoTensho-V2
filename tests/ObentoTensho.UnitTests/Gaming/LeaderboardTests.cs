using ObentoTensho.Core.Gaming.Domain;

namespace ObentoTensho.UnitTests.Gaming;

// docs/srs/21 §4, §8, BR-GAM-08: mùa theo tuần/tháng; điểm tổng hợp xếp ai đạt sớm hơn lên trên khi bằng điểm
public sealed class LeaderboardTests
{
    [Fact]
    public void Mua_tuan_bat_dau_thu_hai_va_dat_ten_theo_tuan_iso()
    {
        // 21/12/2026 là thứ Hai, 27/12 là Chủ nhật
        var season = LeaderboardSeason.Containing(LeaderboardSeason.Week, new DateOnly(2026, 12, 27));
        Assert.Equal(new LeaderboardSeason("2026-W52", new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 28)), season);
        Assert.Equal(season, LeaderboardSeason.Containing(LeaderboardSeason.Week, new DateOnly(2026, 12, 21)));
    }

    [Fact]
    public void Tuan_qua_nam_theo_iso()
    {
        // 1/1/2027 là thứ Sáu, thuộc tuần 53 của năm 2026
        var season = LeaderboardSeason.Containing(LeaderboardSeason.Week, new DateOnly(2027, 1, 1));
        Assert.Equal("2026-W53", season.Key);
        Assert.Equal("2026-W52", season.Previous(LeaderboardSeason.Week).Key);
    }

    [Fact]
    public void Mua_thang_va_mua_truoc()
    {
        var season = LeaderboardSeason.Containing(LeaderboardSeason.Month, new DateOnly(2027, 1, 15));
        Assert.Equal(new LeaderboardSeason("2027-01", new DateOnly(2027, 1, 1), new DateOnly(2027, 2, 1)), season);
        Assert.Equal("2026-12", season.Previous(LeaderboardSeason.Month).Key);
    }

    [Fact]
    public void Bang_diem_thi_ai_dat_som_hon_xep_tren()
    {
        var start = new DateTime(2026, 12, 20, 17, 0, 0, DateTimeKind.Utc);
        var early = LeaderboardScore.Composite(150, start.AddHours(1), start);
        var late = LeaderboardScore.Composite(150, start.AddDays(6), start);
        var higher = LeaderboardScore.Composite(151, start.AddDays(30), start);

        Assert.True(early > late);
        Assert.True(higher > early);
        Assert.Equal(150, LeaderboardScore.Score(late));
        Assert.Equal(151, LeaderboardScore.Score(higher));
    }

    [Fact]
    public void Diem_lon_khong_mat_chinh_xac()
    {
        var start = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var composite = LeaderboardScore.Composite(99_999_999, start.AddDays(31), start);
        Assert.True(composite < Math.Pow(2, 53));
        Assert.Equal(99_999_999, LeaderboardScore.Score(composite));
    }
}
