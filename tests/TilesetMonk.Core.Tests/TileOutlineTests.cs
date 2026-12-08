namespace TilesetMonk.Tests;

public sealed class TileOutlineTests
{
    [Fact]
    public void Hidden_Default_IsOffWithThinDarkLine()
    {
        var outline = TileOutline.Hidden;

        Assert.False(outline.Visible);
        Assert.Equal(0x101010u, outline.Color);
        Assert.Equal(0.15, outline.Width);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.51)]
    [InlineData(double.NaN)]
    public void Width_OutOfRange_Throws(double width) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new TileOutline { Width = width });
}
