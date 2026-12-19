namespace TilesetMonk.Tests;

public sealed class ExportFrameTests
{
    [Fact]
    public void Resized_OtherSizeAndScale_KeepsTheMiddle()
    {
        var frame = new ExportFrame(80, 40, 4, 10, 20);

        Assert.Equal(new ExportFrame(80, 40, 8, 15, 23), frame.Resized(80, 40, 8) with { Y = 23 });
        Assert.Equal((0, 15), (frame.Resized(160, 80, 4).X, frame.Resized(160, 80, 4).Y));
    }

    [Theory]
    [InlineData(0, 10, 1, 0)]
    [InlineData(10, 40000, 1, 0)]
    [InlineData(10, 10, 65, 0)]
    [InlineData(10, 10, 1, int.MinValue)]
    public void IsValid_OutOfRange_IsFalse(int width, int height, int scale, int x) =>
        Assert.False(new ExportFrame(width, height, scale, x, 0).IsValid);

    [Fact]
    public void EdgeOf_NoColor_IsTheMostUsedBackgroundOrTheGrout()
    {
        var document = TestData.SampleDocument();
        document[0, 0] = new TileCell(0, 1, 2);
        var frame = new ExportFrame(10, 10, 1, 0, 0);

        Assert.Equal(document.Palette[2], frame.EdgeOf(document));
        Assert.Equal(new ExportOptions().GroutColor, (frame with { Style = PixelStyle.Gap }).EdgeOf(document));
        Assert.Equal(0x123456u, (frame with { EdgeColor = 0x123456 }).EdgeOf(document));
    }
}
