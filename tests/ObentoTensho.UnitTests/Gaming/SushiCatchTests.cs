using ObentoTensho.Core.Gaming.Domain;

namespace ObentoTensho.UnitTests.Gaming;

// BR-GAM-04 (a): phát lại tất định. Các số mong đợi lấy từ bản JavaScript (Math.imul) để giữ hai bên cho cùng kết quả;
// giao diện khách dùng lại đúng các ca này trong test của mình
public sealed class SushiCatchTests
{
    [Fact]
    public void Mulberry32_ra_cung_day_so_voi_javascript()
    {
        var rng = new Mulberry32(42);
        Assert.Equal([2581720956u, 1925393290u, 3661312704u], new[] { rng.Next(), rng.Next(), rng.Next() });
    }

    [Fact]
    public void Dung_yen_ca_van()
    {
        Assert.Equal(new SushiCatchResult(120, SushiCatch.MaxTicks, 10, 3), SushiCatch.Replay(42, []));
    }

    [Fact]
    public void Co_chuyen_khay()
    {
        int[] moves = [5, 0, 40, 4, 80, 1, 120, 3, 200, 2, 300, 0, 500, 4];
        Assert.Equal(new SushiCatchResult(186, SushiCatch.MaxTicks, 16, 1), SushiCatch.Replay(42, moves));
    }

    [Fact]
    public void Het_mang_thi_dung_som()
    {
        Assert.Equal(new SushiCatchResult(186, 870, 14, 0), SushiCatch.Replay(uint.MaxValue, [0, 1, 2, 3]));
    }

    [Fact]
    public void Thao_tac_sau_luc_het_mang_bi_tu_choi()
    {
        Assert.Null(SushiCatch.Replay(uint.MaxValue, [0, 1, 2, 3, 900, 2]));
    }

    [Theory]
    [InlineData(new[] { 10 })]
    [InlineData(new[] { 10, 1, 11, 2 })]
    [InlineData(new[] { 10, 1, 10, 2 })]
    [InlineData(new[] { 20, 1, 10, 2 })]
    [InlineData(new[] { 10, 5 })]
    [InlineData(new[] { 10, -1 })]
    [InlineData(new[] { -1, 1 })]
    [InlineData(new[] { 1200, 1 })]
    public void Chuoi_thao_tac_sai_luat(int[] moves)
    {
        Assert.Null(SushiCatch.Replay(42, moves));
    }

    [Fact]
    public void Qua_nhieu_thao_tac_bi_tu_choi()
    {
        var moves = Enumerable.Range(0, SushiCatch.MaxMoves + 1).SelectMany(i => new[] { i * SushiCatch.MinMoveGap, i % SushiCatch.Lanes }).ToArray();
        Assert.Null(SushiCatch.Replay(42, moves));
    }
}
