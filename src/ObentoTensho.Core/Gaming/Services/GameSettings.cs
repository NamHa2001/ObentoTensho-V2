using ObentoTensho.Core.Settings.Abstractions;
using ObentoTensho.Core.Settings.Domain;

namespace ObentoTensho.Core.Gaming.Services;

// docs/srs/21 §6: mức vé đọc từ cài đặt (bản chụp trong bộ nhớ), quản lý chỉnh ở trang Cài đặt
public sealed class GameSettings(ISettingsReader settings)
{
    public bool Enabled => settings.GetBool(SettingKeys.GameEnabled);

    public int DailyLoginTickets => settings.GetInt(SettingKeys.GameTicketsDailyLogin);

    public int OrderUnitVnd => settings.GetInt(SettingKeys.GameTicketOrderUnitVnd);

    public int MaxTicketsPerOrder => settings.GetInt(SettingKeys.GameTicketsPerOrderMax);

    public int CheckInTickets => settings.GetInt(SettingKeys.GameTicketsPerCheckIn);

    public int ValidityDays => settings.GetInt(SettingKeys.GameTicketValidityDays);

    // BR-GAM-02
    public int PlaysPerDay => settings.GetInt(SettingKeys.GamePlaysPerDay);

    public string LeaderboardPeriod => settings.Get(SettingKeys.GameLeaderboardPeriod);

    // 1 vé mỗi OrderUnitVnd của giá trị đơn, tối đa MaxTicketsPerOrder
    public int OrderTickets(decimal amount) =>
        amount <= 0 ? 0 : (int)Math.Min(MaxTicketsPerOrder, Math.Floor(amount / OrderUnitVnd));
}
