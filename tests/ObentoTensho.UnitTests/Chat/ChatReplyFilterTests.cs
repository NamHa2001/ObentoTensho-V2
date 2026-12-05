using ObentoTensho.Core.Chat.Domain;
using ObentoTensho.Core.Chat.Services;

namespace ObentoTensho.UnitTests.Chat;

// docs/srs/24 §9.3, BR-BOT-08: câu trả lời chỉ dẫn tới trang của quán, không mang HTML, link ngoài, SĐT/email lạ
public sealed class ChatReplyFilterTests
{
    private const string Shop = "0281234567";
    private const string ShopEmail = "lienhe@tensho.vn";
    private static readonly string[] OwnUrls = ["https://www.facebook.com/obentotensho", string.Empty];

    [Theory]
    [InlineData("/menu", true)]
    [InlineData("/menu/com-ga", true)]
    [InlineData("/menu?danhMuc=com-hop", true)]
    [InlineData("/khuyen-mai/khai-truong", true)]
    [InlineData("/tin-tuc/khong-gian-moi", true)]
    [InlineData("/tai-khoan/diem-thuong", true)]
    [InlineData("/dat-ban#gio", true)]
    [InlineData("/menus", false)]
    [InlineData("/admin", false)]
    [InlineData("/tai-khoan/don-hang", false)]
    [InlineData("//evil.example/menu", false)]
    [InlineData("menu", false)]
    [InlineData("https://obento.example/menu", false)]
    public void Chi_cho_duong_dan_trang_khach(string url, bool allowed)
    {
        Assert.Equal(allowed, ChatReplyFilter.IsAllowedPath(url));
    }

    [Theory]
    [InlineData("[Đặt bàn](/dat-ban)", "[Đặt bàn](/dat-ban)")]
    [InlineData("[Bấm đây](https://evil.example)", "Bấm đây")]
    [InlineData("[Bấm đây](javascript:alert(1))", "Bấm đây")]
    [InlineData("[Quản trị](/admin)", "Quản trị")]
    [InlineData("Xem www.evil.example nhé", "Xem nhé")]
    [InlineData("Xem http://evil.example/a?b=c nhé", "Xem nhé")]
    [InlineData("<b>Cơm gà</b> <img src=x onerror=alert(1)>ngon", "Cơm gà ngon")]
    [InlineData("Giá < 50.000đ và > 30.000đ", "Giá < 50.000đ và > 30.000đ")]
    [InlineData("Gọi 0281234567 hoặc 0909 999 888", "Gọi 0281234567 hoặc")]
    [InlineData("Mail lienhe@tensho.vn hoặc hack@evil.example", "Mail lienhe@tensho.vn hoặc")]
    public void Loc_cau_tra_loi(string reply, string expected)
    {
        Assert.Equal(expected, ChatReplyFilter.Clean(reply, Shop, ShopEmail));
    }

    [Theory]
    [InlineData("Theo dõi https://www.facebook.com/obentotensho nhé", "Theo dõi https://www.facebook.com/obentotensho nhé")]
    [InlineData("Xem https://www.facebook.com/obentotensho.", "Xem https://www.facebook.com/obentotensho.")]
    [InlineData("Xem https://www.facebook.com/obentotensho/photos", "Xem https://www.facebook.com/obentotensho/photos")]
    [InlineData("[Facebook](https://www.facebook.com/obentotensho)", "[Facebook](https://www.facebook.com/obentotensho)")]
    [InlineData("Xem https://www.facebook.com/obentotensho-gia nhé", "Xem nhé")]
    [InlineData("Xem https://www.facebook.com/obentotensho/../evil nhé", "Xem nhé")]
    [InlineData("Xem https://www.facebook.com/evil nhé", "Xem nhé")]
    public void Chi_giu_link_mang_xa_hoi_cua_quan_trong_cai_dat(string reply, string expected)
    {
        Assert.Equal(expected, ChatReplyFilter.Clean(reply, Shop, ShopEmail, OwnUrls));
    }

    [Fact]
    public void Cau_tra_loi_qua_dai_bi_cat_de_gui_lai_trong_lich_su_van_hop_le()
    {
        var clean = ChatReplyFilter.Clean(new string('a', 5000), Shop, ShopEmail);

        Assert.Equal(ChatLimits.AssistantTextMaxLength, clean.Length);
        Assert.EndsWith("…", clean, StringComparison.Ordinal);
    }
}
