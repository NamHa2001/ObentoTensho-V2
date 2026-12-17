using ObentoTensho.Core.Gaming.Domain;

namespace ObentoTensho.UnitTests.Gaming;

// BR-GAM-10, SEC-36
public sealed class NicknameRulesTests
{
    [Fact]
    public void Chuan_hoa_bo_khoang_trang_thua()
    {
        Assert.Equal("Mèo Ú", NicknameRules.Normalize("  Mèo   Ú "));
    }

    [Theory]
    [InlineData("Mèo Ú")]
    [InlineData("sushi_lover.99")]
    [InlineData("おにぎり太郎")]
    [InlineData("Melon")]
    [InlineData("Pecan-pie")]
    public void Ten_hop_le(string nickname)
    {
        Assert.True(NicknameRules.HasValidFormat(nickname));
        Assert.False(NicknameRules.IsBanned(nickname));
    }

    [Theory]
    [InlineData("_bat-dau-ky-hieu")]
    [InlineData("tên<b>")]
    [InlineData("a@b.vn")]
    public void Sai_dinh_dang(string nickname)
    {
        Assert.False(NicknameRules.HasValidFormat(nickname));
    }

    [Theory]
    [InlineData("Obento Fan")]
    [InlineData("TENSHO.vn")]
    [InlineData("Nhân Viên Quán")]
    [InlineData("A.d.m.i.n")]
    [InlineData("đéo sợ")]
    [InlineData("Sdt 0912345678")]
    public void Bi_chan(string nickname)
    {
        Assert.True(NicknameRules.IsBanned(nickname));
    }
}
