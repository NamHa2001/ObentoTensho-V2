using ObentoTensho.Infrastructure.Redis;

namespace ObentoTensho.UnitTests.Security;

// PERF-46: máy dev và host thử dùng chung một CSDL Redis, tiền tố khóa sai thì dừng ngay khi khởi động
public sealed class RedisOptionsTests
{
    [Theory]
    [InlineData("dev:")]
    [InlineData("host:")]
    [InlineData("t1a2b3c4d5e6f:")]
    public void Tien_to_hop_le(string prefix)
    {
        Assert.True(RedisOptions.IsValidKeyPrefix(prefix));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(":")]
    [InlineData("host")]
    [InlineData("Host:")]
    [InlineData("host:v1:")]
    [InlineData("-host:")]
    [InlineData("host *:")]
    public void Tien_to_sai_dang(string? prefix)
    {
        Assert.False(RedisOptions.IsValidKeyPrefix(prefix));
    }

    [Fact]
    public void Chua_co_chuoi_ket_noi_thi_khong_bat_redis()
    {
        Assert.False(new RedisOptions { ConnectionString = " " }.Enabled);
        Assert.True(new RedisOptions { ConnectionString = "localhost:6379" }.Enabled);
    }
}
