namespace TilesetMonk.Tests;

public sealed class ExportFrameTests
{
    [Fact]
    public void Resized_OtherSizeAndScale_KeepsTheMiddle()
    {
        var frame = new ExportFrame(80, 40, 4, 10, 20);

        // The corner would be 22.5 tile pixels down: halves go to the even number.
        Assert.Equal(new ExportFrame(80, 40, 8, 15, 22), frame.Resized(80, 40, 8));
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

    [Theory]
    [InlineData(1200, 630, 1, 2)]
    [InlineData(1280, 720, 15, 16)]
    [InlineData(1500, 500, 3, 4)]
    public void Resized_ScaleUpAndDownAgain_DoesNotWalk(int width, int height, int scale, int other)
    {
        for (var start = -20; start <= 20; start++)
        {
            var frame = new ExportFrame(width, height, scale, start, start);
            for (var i = 0; i < 10; i++)
            {
                frame = frame.Resized(width, height, other).Resized(width, height, scale);
            }

            Assert.InRange(frame.X, start - 1, start + 1);
            Assert.InRange(frame.Y, start - 1, start + 1);
        }
    }

    [Fact]
    public void CenteredOn_SmallerAndLargerThanTheDrawing_IsInTheMiddle()
    {
        var document = TestData.SampleDocument();
        var (width, height) = (document.Pixels.Width, document.Pixels.Height);

        var small = new ExportFrame(10, 10, 5, 99, 99).CenteredOn(document);
        var large = new ExportFrame(width + 3, height + 4, 1, 0, 0).CenteredOn(document);

        Assert.Equal(((width - 2) / 2, (height - 2) / 2), (small.X, small.Y));
        Assert.Equal((-2, -2), (large.X, large.Y));
    }
}
