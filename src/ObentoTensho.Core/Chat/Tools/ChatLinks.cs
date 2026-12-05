namespace ObentoTensho.Core.Chat.Tools;

// Đường dẫn trang khách (khớp web/projects/customer app.routes.ts); câu trả lời chỉ được dẫn tới các trang này (BR-BOT-08)
public static class ChatLinks
{
    public const string Menu = "/menu";
    public const string Reservation = "/dat-ban";
    public const string Cart = "/gio-hang";
    public const string Lookup = "/tra-cuu";
    public const string Contact = "/lien-he";
    public const string Promotions = "/khuyen-mai";
    public const string About = "/gioi-thieu";
    public const string Privacy = "/chinh-sach-bao-mat";
    public const string Terms = "/dieu-khoan";
    public const string Cancellation = "/chinh-sach-huy-hoan";
    public const string Loyalty = "/tai-khoan/diem-thuong";
    public const string News = "/tin-tuc";

    // Hậu tố khóa cài đặt social.* (Cài đặt > Mạng xã hội)
    public static readonly IReadOnlyList<string> SocialNetworks = ["facebook", "zalo", "instagram", "tiktok", "youtube"];

    public static string MenuItem(string slug) => $"{Menu}/{slug}";

    // Trang Thực đơn đọc danh mục từ ?danhMuc=
    public static string MenuCategory(string slug) => $"{Menu}?danhMuc={Uri.EscapeDataString(slug)}";

    public static string Promotion(string slug) => $"{Promotions}/{slug}";

    public static string NewsArticle(string slug) => $"{News}/{slug}";
}
