using ObentoTensho.Core.Chat.Services;

namespace ObentoTensho.UnitTests.Chat;

// docs/srs/24 BR-BOT-04: che SĐT/email khách trước khi gửi mô hình, không che giá tiền, mã đơn, ngày giờ
public sealed class ChatPrivacyTests
{
    private const string Shop = "028 1234 5678";
    private const string ShopEmail = "lienhe@tensho.vn";

    [Theory]
    [InlineData("0912345678")]
    [InlineData("0912 345 678")]
    [InlineData("0912.345.678")]
    [InlineData("0912-345-678")]
    [InlineData("+84 912 345 678")]
    [InlineData("84912345678")]
    [InlineData("+84912345678")]
    public void Che_cac_kieu_viet_SDT(string phone)
    {
        Assert.Equal($"Số mình {ChatPrivacy.PhoneMask} nhé", ChatPrivacy.Mask($"Số mình {phone} nhé", Shop, ShopEmail));
    }

    [Theory]
    [InlineData("Món này 65.000đ phải không")]
    [InlineData("Tiệc 1.500.000đ cho 10 người")]
    [InlineData("Giá 150000 hả")]
    [InlineData("Đơn OBT-TK-WZ30-C40C của mình")]
    [InlineData("Ngày 04/12/2026 lúc 10:30")]
    [InlineData("Bàn cho 12 người")]
    public void Khong_che_gia_tien_ma_don_ngay_gio(string text)
    {
        Assert.Equal(text, ChatPrivacy.Mask(text, Shop, ShopEmail));
    }

    [Theory]
    [InlineData("02812345678")]
    [InlineData("+84 28 1234 5678")]
    [InlineData("028.1234.5678")]
    public void Giu_so_cua_quan_du_viet_kieu_nao(string phone)
    {
        Assert.Equal($"Gọi {phone} được không", ChatPrivacy.Mask($"Gọi {phone} được không", Shop, ShopEmail));
    }

    [Fact]
    public void Che_email_khach_giu_email_quan_khong_phan_biet_hoa_thuong()
    {
        Assert.Equal(
            $"Mail mình {ChatPrivacy.EmailMask}, mail quán LienHe@Tensho.vn",
            ChatPrivacy.Mask("Mail mình an.nguyen+test@gmail.com, mail quán LienHe@Tensho.vn", Shop, ShopEmail));
    }

    [Fact]
    public void Quan_chua_co_SDT_thi_che_moi_SDT()
    {
        Assert.Equal($"Gọi {ChatPrivacy.PhoneMask}", ChatPrivacy.Mask("Gọi 02812345678", string.Empty, string.Empty));
    }
}
