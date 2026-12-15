namespace AsciiCanvas.Tests;

public sealed class CanvasPictureTests
{
    [Fact]
    public void Constructor_Pixels_KeepsACopy()
    {
        uint[] pixels = [0x102030, 0x405060];

        var picture = new CanvasPicture(2, 1, pixels);
        pixels[0] = 0;

        Assert.Equal([0x102030u, 0x405060u], picture.Pixels.ToArray());
        Assert.Equal(2, picture.Width);
        Assert.Equal(1, picture.Height);
    }

    [Fact]
    public void Constructor_WrongPixelCount_Throws() =>
        Assert.Throws<ArgumentException>(() => new CanvasPicture(2, 2, [0, 0, 0]));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(CanvasPicture.MaxSize + 1, 1)]
    public void Constructor_SizeOutOfRange_Throws(int width, int height) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new CanvasPicture(width, height, new uint[Math.Max(0, width * height)]));
}
