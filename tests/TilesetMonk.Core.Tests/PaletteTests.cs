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

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(3, 2)]
    public void Contrasting_Background_IsNextColorOrElseTheOneBefore(byte background, byte expected) =>
        Assert.Equal(expected, TestData.FourColors().Contrasting(background));

    [Fact]
    public void Contrasting_NextLooksTheSame_SkipsToOneThatLooksDifferent()
    {
        var palette = new Palette([0x101010, 0x101010, 0x808080]);

        Assert.Equal(2, palette.Contrasting(0));
    }

    [Fact]
    public void Contrasting_AllColorsTheSame_GivesBackgroundBack() =>
        Assert.Equal(1, new Palette([0x202020, 0x202020]).Contrasting(1));

    [Fact]
    public void IndexOf_Color_IsTheFirstEqualOrMinusOne()
    {
        var palette = new Palette([0x000000, 0x102030, 0x102030]);

        Assert.Equal(1, palette.IndexOf(0x102030));
        Assert.Equal(-1, palette.IndexOf(0x102031));
    }
}
