namespace TilesetMonk.Tests;

public sealed class TileMaskTests
{
    [Fact]
    public void Parse_Rows_ReadsPixelsAndCountsSetOnes()
    {
        var mask = TileMask.Parse("#.#", ".#.", "#.#", ".#.", "#.#");

        Assert.Equal(3, mask.Width);
        Assert.Equal(5, mask.Height);
        Assert.Equal(8, mask.SetCount);
        Assert.True(mask[0, 0]);
        Assert.False(mask[1, 0]);
        Assert.True(mask[1, 1]);
    }

    [Fact]
    public void ToRows_AfterParse_ReturnsSameRows()
    {
        string[] rows = ["##.", "#.#", "...", "#.#", ".##"];

        var mask = TileMask.Parse(rows);

        Assert.Equal(rows, mask.ToRows());
    }

    [Theory]
    [InlineData("##", "#")]
    [InlineData("#x")]
    public void Parse_BadRows_Throws(params string[] rows) =>
        Assert.Throws<ArgumentException>(() => TileMask.Parse(rows));

    [Fact]
    public void With_ChangedPixel_ReturnsNewMaskAndKeepsOriginal()
    {
        var mask = TileMask.Parse("...", "...");

        var changed = mask.With(2, 1, true);

        Assert.False(mask[2, 1]);
        Assert.True(changed[2, 1]);
        Assert.Equal(1, changed.SetCount);
    }

    [Fact]
    public void With_SameValue_ReturnsSameInstance()
    {
        var mask = TileMask.Parse("#.");

        Assert.Same(mask, mask.With(0, 0, true));
    }

    [Fact]
    public void Equals_SamePixels_IsTrue()
    {
        var a = TileMask.Parse("#.", ".#");
        var b = TileMask.Parse("#.", ".#");

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, TileMask.Parse("#.", "##"));
    }
}
