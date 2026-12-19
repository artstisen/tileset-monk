namespace TilesetMonk.Tests;

public sealed class PixelStampTests
{
    [Fact]
    public void Constructor_EnlargedPixelArt_IsBroughtBack()
    {
        // A 10 x 8 drawing of different colors, each pixel saved as a block of 6 x 6.
        var pixels = Enlarged(10, 8, 6, (x, y) => (x, y) == (0, 0) ? null : (uint)((y * 10) + x));

        var stamp = new PixelStamp(60, 48, pixels);

        Assert.Equal((10, 8, 6), (stamp.Width, stamp.Height, stamp.Scale));
        Assert.Null(stamp[0, 0]);
        Assert.Equal(79u, stamp[9, 7]);
    }

    [Fact]
    public void Constructor_OnePixelOff_IsUsedAsItIs()
    {
        var pixels = Enlarged(10, 8, 6, (x, y) => (uint)((y * 10) + x));
        pixels[1] = 0xFFFFFF;

        Assert.Equal((60, 48, 1), Size(new PixelStamp(60, 48, pixels)));
    }

    [Fact]
    public void Constructor_FewLargeAreas_IsUsedAsItIs()
    {
        // Two halves of one color each: blocks of 16, but no enlarged drawing of 2 x 2 pixels.
        var pixels = Enlarged(2, 2, 16, (x, _) => (uint)x);

        Assert.Equal((32, 32, 1), Size(new PixelStamp(32, 32, pixels)));
    }

    [Fact]
    public void Constructor_WrongNumberOfPixels_Throws() =>
        Assert.Throws<ArgumentException>(() => new PixelStamp(3, 3, new uint?[8]));

    [Fact]
    public void At_Place_GivesTheOpaquePixelsThere()
    {
        var stamp = new PixelStamp(2, 2, [null, 1, 2, null]);

        Assert.Equal([(11, 20, 1u), (10, 21, 2u)], stamp.At(10, 20));
    }

    [Fact]
    public void Load_TransparentPicture_LeavesTheTransparentPixelsOut()
    {
        var stamp = PixelStamp.Load(TestData.File("tile-example4.png"));

        Assert.Equal((3, 5, 1), Size(stamp));
        Assert.Null(stamp[0, 0]);
        Assert.Equal(0x000000u, stamp[1, 0]);
    }

    private static (int Width, int Height, int Scale) Size(PixelStamp stamp) => (stamp.Width, stamp.Height, stamp.Scale);

    private static uint?[] Enlarged(int width, int height, int scale, Func<int, int, uint?> color) =>
        [.. from y in Enumerable.Range(0, height * scale) from x in Enumerable.Range(0, width * scale) select color(x / scale, y / scale)];
}
