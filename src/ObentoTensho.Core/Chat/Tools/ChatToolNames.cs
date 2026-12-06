namespace ObentoTensho.Core.Chat.Tools;

// docs/srs/24 §6: tên công cụ mô hình được gọi; mọi công cụ chỉ đọc dữ liệu công khai
public static class ChatToolNames
{
    public const string FindMenuItems = "find_menu_items";
    public const string GetMenuItem = "get_menu_item";
    public const string GetOpeningHours = "get_opening_hours";
    public const string GetPromotions = "get_promotions";
    public const string GetStoreInfo = "get_store_info";
    public const string GetPolicy = "get_policy";
    public const string GetPaymentMethods = "get_payment_methods";
    public const string GetNews = "get_news";
    public const string GetReservationAvailability = "get_reservation_availability";

    // Chỉ báo hiệu cho khung chat hiện form để lại SĐT; không ghi dữ liệu (§16.1 mục 4)
    public const string OfferCallback = "offer_callback";
}
