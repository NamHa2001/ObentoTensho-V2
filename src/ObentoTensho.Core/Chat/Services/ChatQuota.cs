using ObentoTensho.Contracts.Enums;
using ObentoTensho.Core.Auth.Abstractions;
using ObentoTensho.Core.Common;
using ObentoTensho.Core.Customers.Abstractions;
using ObentoTensho.Core.Settings.Abstractions;
using ObentoTensho.Core.Settings.Domain;
using ObentoTensho.Core.Time;

namespace ObentoTensho.Core.Chat.Services;

// docs/srs/24 BR-BOT-07: số câu hỏi toàn quán mỗi ngày (giờ VN). Vượt chat.dailyLimit ⇒ trợ lý nghỉ tới 0h, báo SuperAdmin một lần/ngày.
// Bộ đếm ở bộ nhớ tiến trình (giai đoạn 1 không thêm bảng): khởi động lại máy chủ thì đếm lại từ 0, khóa thư theo ngày vẫn chặn báo trùng.
public sealed class ChatQuota(
    IActionThrottle throttle,
    ISettingsReader settings,
    IStaffRepository staff,
    IAdminEmailOutbox adminEmails,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<bool> TryTakeAsync(CancellationToken cancellationToken)
    {
        var today = clock.TodayLocal;
        var endOfDay = clock.ToUtc(today.AddDays(1), TimeOnly.MinValue) - clock.UtcNow;
        var used = throttle.Increment($"chat:day:{today:yyyyMMdd}", endOfDay > TimeSpan.Zero ? endOfDay : TimeSpan.FromMinutes(1));
        var limit = settings.GetInt(SettingKeys.ChatDailyLimit);
        if (used <= limit)
        {
            return true;
        }

        // Chỉ câu đầu tiên vượt mới gửi báo, các câu sau không chạm CSDL
        if (used == limit + 1)
        {
            await AlertAsync(limit, cancellationToken);
        }

        return false;
    }

    private async Task AlertAsync(int limit, CancellationToken cancellationToken)
    {
        var message = $"Trợ lý chat đã nhận đủ {limit} câu hỏi hôm nay (hạn mức trong Cài đặt > Trợ lý chat) và tạm nghỉ tới 0h. Khách hỏi tiếp sẽ nhận câu dự phòng kèm số điện thoại quán.";
        var key = $"chat-limit:{clock.TodayLocal:yyyyMMdd}";
        foreach (var email in await staff.ListActiveEmailsAsync([StaffRole.SuperAdmin], cancellationToken))
        {
            adminEmails.EnqueueAlert(email, message, key);
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DuplicateKeyException)
        {
            // Hôm nay đã báo (máy chủ khởi động lại giữa ngày) — không báo lại
        }
    }
}
