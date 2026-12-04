using ObentoTensho.Infrastructure.Chat;

namespace ObentoTensho.UnitTests.Chat;

// docs/srs/24 §8: cấu hình nhà cung cấp sai thì máy chủ không khởi động, không âm thầm trả câu dự phòng
public sealed class ChatOptionsTests
{
    [Theory]
    [InlineData("none", null, null, true)]
    [InlineData("google", "k", "m", true)]
    [InlineData("google", null, "m", false)]
    [InlineData("google", "k", " ", false)]
    [InlineData("Google", "k", "m", false)]
    [InlineData("other", "k", "m", false)]
    public void Nha_cung_cap_hop_le_va_google_phai_co_khoa_va_mo_hinh(string provider, string? key, string? model, bool valid)
    {
        Assert.Equal(valid, new ChatOptions { Provider = provider, ApiKey = key, Model = model }.IsValid());
    }
}
