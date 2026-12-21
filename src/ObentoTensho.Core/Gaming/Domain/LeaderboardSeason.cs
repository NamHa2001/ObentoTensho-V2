using System.Globalization;

namespace ObentoTensho.Core.Gaming.Domain;

// docs/srs/21 §4: mùa xếp hạng theo tuần (thứ Hai 00:00 giờ VN) hoặc theo tháng, chọn ở cài đặt game.leaderboardPeriod.
// Mốc thời gian theo giờ của quán, lưu UTC
public sealed record LeaderboardSeason(string Key, DateOnly StartLocal, DateOnly EndLocal)
{
    public const string Week = "week";
    public const string Month = "month";

    public static LeaderboardSeason Containing(string period, DateOnly localDate)
    {
        if (string.Equals(period, Month, StringComparison.Ordinal))
        {
            var first = new DateOnly(localDate.Year, localDate.Month, 1);
            return new(first.ToString("yyyy-MM", CultureInfo.InvariantCulture), first, first.AddMonths(1));
        }

        var monday = localDate.AddDays(-(((int)localDate.DayOfWeek + 6) % 7));
        var day = monday.ToDateTime(TimeOnly.MinValue);
        var key = string.Create(CultureInfo.InvariantCulture, $"{ISOWeek.GetYear(day)}-W{ISOWeek.GetWeekOfYear(day):00}");
        return new(key, monday, monday.AddDays(7));
    }

    public LeaderboardSeason Previous(string period) => Containing(period, StartLocal.AddDays(-1));
}
