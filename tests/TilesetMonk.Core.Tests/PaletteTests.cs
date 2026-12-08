namespace TilesetMonk.Tests;

public sealed class PaletteTests
{
    [Fact]
    public void Nearest_Color_ReturnsClosestIndex()
    {
        var palette = TestData.FourColors();

        Assert.Equal(0, palette.Nearest(0x000000));
        Assert.Equal(1, palette.Nearest(0xB07030));
        Assert.Equal(3, palette.Nearest(0xFFFFFF));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(257)]
    public void Constructor_CountOutOfRange_Throws(int count) =>
        Assert.Throws<ArgumentException>(() => new Palette(new uint[count]));
}
