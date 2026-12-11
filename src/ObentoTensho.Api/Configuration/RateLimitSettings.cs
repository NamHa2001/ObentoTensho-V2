namespace ObentoTensho.Api.Configuration;

// docs/srs/03 §2. Số liệu đo lại bằng k6 trước khi chạy thật (D-07)
public sealed class RateLimitSettings
{
    public const string SectionName = "RateLimiting";

    // Đăng nhập, đăng ký, các bước 2FA, nhận lời mời, đổi mật khẩu
    public int LoginPerMinute { get; set; } = 10;

    // docs/srs/03 §2 `reservation`: tạo đặt bàn (giới hạn chính là theo SĐT — BR-RSV-20; IP chỉ chặn lạm dụng thô)
    public int ReservationPerHour { get; set; } = 10;

    // BR-ORD-20 `order`: mỗi IP tối đa 10 đơn/giờ (giới hạn chính là theo SĐT)
    public int OrderPerHour { get; set; } = 10;

    // BR-VCH-12 `voucher`: kiểm mã voucher, chống dò mã
    public int VoucherValidatePerMinute { get; set; } = 10;

    // docs/srs/03 §2 `contact`: liên hệ, newsletter (giới hạn 3/giờ/email nằm ở tầng nghiệp vụ)
    public int ContactPerHour { get; set; } = 5;

    // docs/srs/24 §9.1 `chat`: câu hỏi gửi chatbot (hạn mức toàn quán mỗi ngày nằm ở tầng nghiệp vụ)
    public int ChatPerMinute { get; set; } = 10;

    // docs/srs/24 §17 R1 `chat-read`: khung chat đọc lại cuộc chat (mở lại khung, nối lại realtime); tách khỏi `chat` để không ăn lượt hỏi
    public int ChatReadPerMinute { get; set; } = 60;

    // `address`: gợi ý địa chỉ giao hàng khi khách gõ (mỗi lần ngừng gõ một yêu cầu; có thể tốn phí Google)
    public int AddressPerMinute { get; set; } = 40;

    // `lookup`: tra cứu/hủy đặt bàn và đơn theo mã
    public int LookupPerMinute { get; set; } = 10;

    // Mọi yêu cầu còn lại
    public int GeneralPerMinute { get; set; } = 100;

    // Yêu cầu trang quản trị đã đăng nhập: tính theo từng tài khoản nhân viên, không theo IP (nhân viên cùng Wi-Fi quán chung một IP)
    public int StaffPerMinute { get; set; } = 300;
}
