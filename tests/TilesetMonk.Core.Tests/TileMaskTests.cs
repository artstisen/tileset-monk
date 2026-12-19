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

    [Fact]
    public void Outline_SinglePixel_HasFourSides()
    {
        var mask = TileMask.Parse("...", ".#.", "...");

        var strips = mask.Outline(0.25);

        Assert.Equal(
            [new PixelRect(1, 1, 0.25, 1), new PixelRect(1.75, 1, 0.25, 1), new PixelRect(1, 1, 1, 0.25), new PixelRect(1, 1.75, 1, 0.25)],
            strips);
    }

    [Fact]
    public void Outline_TouchingPixels_HaveNoLineBetweenThem()
    {
        var mask = TileMask.Parse("##");

        var strips = mask.Outline(0.25);

        // Each pixel keeps the top, the bottom and its outer side: no strip on the shared edge at x = 1.
        Assert.Equal(6, strips.Count);
        Assert.DoesNotContain(strips, s => s.X is > 0.5 and < 1.5 && s.Height > 0.5);
    }

    [Fact]
    public void Outline_Ring_OutlinesTheHoleToo()
    {
        var mask = TileMask.Parse("###", "#.#", "###");

        var strips = mask.Outline(0.25);

        // The four pixels around the hole each get a strip on the side that faces it.
        Assert.Contains(new PixelRect(0.75, 1, 0.25, 1), strips);
        Assert.Contains(new PixelRect(2, 1, 0.25, 1), strips);
        Assert.Contains(new PixelRect(1, 0.75, 1, 0.25), strips);
        Assert.Contains(new PixelRect(1, 2, 1, 0.25), strips);
    }

    [Fact]
    public void Outline_InnerCorner_GetsCornerSquare()
    {
        var mask = TileMask.Parse("#.", "##");

        var strips = mask.Outline(0.25);

        // Pixel (0,1) has set neighbours above and to the right, and the pixel across the corner (1,0) is clear.
        Assert.Contains(new PixelRect(0.75, 1, 0.25, 0.25), strips);
    }

    [Fact]
    public void Outline_EmptyTile_HasNoStrips() => Assert.Empty(TileMask.Parse("...", "...").Outline(0.15));

    [Theory]
    [InlineData(0)]
    [InlineData(0.6)]
    public void Outline_WidthOutOfRange_Throws(double width) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TileMask.Parse("#").Outline(width));

    [Fact]
    public void FlipHorizontal_Mask_MirrorsLeftToRight() =>
        Assert.Equal(TileMask.Parse("..#", ".##", "..."), TileMask.Parse("#..", "##.", "...").FlipHorizontal());

    [Fact]
    public void FlipVertical_Mask_MirrorsTopToBottom() =>
        Assert.Equal(TileMask.Parse("...", "##.", "#.."), TileMask.Parse("#..", "##.", "...").FlipVertical());

    [Fact]
    public void Invert_Mask_SwapsSetAndClearPixels() =>
        Assert.Equal(TileMask.Parse(".##", "..#", "###"), TileMask.Parse("#..", "##.", "...").Invert());

    [Fact]
    public void Cleared_Mask_HasNoSetPixelsAndTheSameSize()
    {
        var cleared = TileMask.Parse("#..", "##.", "...").Cleared();

        Assert.Equal(0, cleared.SetCount);
        Assert.Equal((3, 3), (cleared.Width, cleared.Height));
    }

    [Theory]
    [InlineData("##", false)]
    [InlineData("..", false)]
    [InlineData("#.", true)]
    public void HasShape_Mask_NeedsSetAndClearPixels(string row, bool expected) => Assert.Equal(expected, TileMask.Parse(row).HasShape);

    [Fact]
    public void Parse_TooLarge_Throws()
    {
        Assert.Throws<ArgumentException>(() => TileMask.Parse(new string('.', TileMask.MaxSize + 1)));
        Assert.Throws<ArgumentException>(() => TileMask.Parse([.. Enumerable.Repeat(".", TileMask.MaxSize + 1)]));
    }
}
