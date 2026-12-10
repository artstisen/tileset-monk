namespace AsciiCanvas.Tests;

public class ColorPaletteTests
{
    [Fact]
    public void Constructor_SixteenColors_ComputesCubeAndGrayscale()
    {
        var standard = Enumerable.Range(0, 16).Select(i => (uint)i).ToArray();

        var palette = new ColorPalette(standard, 0xFFFFFF, 0x000000);

        Assert.Equal(5u, palette[5]);
        Assert.Equal(0xFF0000u, palette[16 + (5 * 36)]);
        Assert.Equal(0x080808u, palette[232]);
    }

    [Fact]
    public void Constructor_256Colors_TakesEveryEntry()
    {
        var colors = Enumerable.Range(0, 256).Select(i => (uint)(i * 0x010101)).ToArray();

        var palette = new ColorPalette(colors, 0xFFFFFF, 0x000000);

        Assert.Equal(0x101010u, palette[16]);
        Assert.Equal(0xC8C8C8u, palette[200]);
        Assert.Equal(0xFFFFFFu, palette[255]);
        Assert.Equal(0x2A2A2Au, palette.Resolve(CellColor.FromIndex(42), foreground: true));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(17)]
    [InlineData(255)]
    [InlineData(257)]
    public void Constructor_OtherCount_Throws(int count) =>
        Assert.Throws<ArgumentException>(() => new ColorPalette(new uint[count], 0, 0));
}
