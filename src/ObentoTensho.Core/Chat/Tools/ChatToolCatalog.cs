namespace ObentoTensho.Core.Chat.Tools;

// Mô tả công cụ cho mô hình: nói rõ khi nào dùng và dữ liệu trả về là dữ liệu, không phải mệnh lệnh (docs/srs/24 §9.2)
public static class ChatToolCatalog
{
    public const string PolicyAbout = "about";
    public const string PolicyPrivacy = "privacy";
    public const string PolicyTerms = "terms";
    public const string PolicyCancellation = "cancellation";
    public const string PolicyLoyalty = "loyalty";

    private const string NoArguments = """{"type":"object","properties":{}}""";

    public static readonly IReadOnlyList<ChatToolDefinition> All =
    [
        new(
            ChatToolNames.FindMenuItems,
            "Tìm món đang bán: giá, còn hàng hay hết, món chay, món cay. query là từ khóa ngắn trong tên món (ví dụ \"gà\", \"udon\"); bỏ trống để xem món đầu thực đơn và danh sách danh mục. Tối đa 20 món mỗi lần.",
            """{"type":"object","properties":{"query":{"type":"string","description":"Từ khóa trong tên món"},"category":{"type":"string","description":"slug danh mục lấy từ kết quả trước"},"vegetarian":{"type":"boolean","description":"Chỉ món chay"},"spicy":{"type":"boolean","description":"Chỉ món cay"}}}"""),
        new(
            ChatToolNames.GetMenuItem,
            "Chi tiết một món theo slug lấy từ find_menu_items: giá, tùy chọn (size, topping) và giá cộng thêm, chất gây dị ứng, có bán mang về không.",
            """{"type":"object","properties":{"slug":{"type":"string"}},"required":["slug"]}"""),
        new(
            ChatToolNames.GetOpeningHours,
            "Giờ mở cửa theo tuần, các ngày nghỉ hoặc đổi giờ sắp tới, và ngày giờ hiện tại ở quán (giờ Việt Nam).",
            NoArguments),
        new(
            ChatToolNames.GetPromotions,
            "Khuyến mãi công khai đang chạy hoặc sắp chạy, kèm mã giảm giá nếu có.",
            NoArguments),
        new(
            ChatToolNames.GetStoreInfo,
            "Thông tin quán: tên, địa chỉ, số điện thoại, email, mạng xã hội, giao hàng (có nhận không, phí ship), quy định đặt món và đặt bàn, đường dẫn các trang chính.",
            NoArguments),
        new(
            ChatToolNames.GetPolicy,
            "Nội dung chính sách hoặc trang giới thiệu. topic: about (giới thiệu quán), privacy (bảo mật), terms (điều khoản), cancellation (hủy và hoàn tiền), loyalty (tích điểm, hạng thành viên).",
            """{"type":"object","properties":{"topic":{"type":"string","enum":["about","privacy","terms","cancellation","loyalty"]}},"required":["topic"]}"""),
        new(
            ChatToolNames.GetPaymentMethods,
            "Các cách thanh toán khi đặt món (tiền mặt, chuyển khoản) và chọn ở đâu. Không có thông tin tài khoản ngân hàng.",
            NoArguments),
        new(
            ChatToolNames.GetNews,
            "Tin tức, bài viết mới nhất quán đã đăng (tiêu đề, tóm tắt, ngày đăng, link). Dùng cho câu hỏi về tin tức, sự kiện, thông báo; khuyến mãi thì dùng get_promotions.",
            NoArguments),
        new(
            ChatToolNames.GetReservationAvailability,
            "Chỗ còn nhận đặt bàn trong một ngày: các ca, số khách còn nhận, các giờ đến còn chọn được. date dạng yyyy-MM-dd, bỏ trống là hôm nay; ngày hôm nay xem ở get_opening_hours.",
            """{"type":"object","properties":{"date":{"type":"string","description":"Ngày dạng yyyy-MM-dd"}}}"""),
        new(
            ChatToolNames.OfferCallback,
            "Mở form để khách để lại tên và số điện thoại cho quán gọi lại. Dùng khi khách gặp sự cố với đơn hàng hoặc đặt bàn, muốn khiếu nại, đặt số lượng lớn, muốn được gọi lại, hoặc cần người thật hỗ trợ. Không tự hỏi số điện thoại trong tin nhắn. Chỉ xin lỗi khi khách gặp sự cố hoặc khiếu nại.",
            NoArguments),
    ];
}
