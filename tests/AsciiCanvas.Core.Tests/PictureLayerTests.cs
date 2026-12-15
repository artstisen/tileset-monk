namespace AsciiCanvas.Tests;

public sealed class PictureLayerTests
{
    private static readonly CanvasPicture _picture = new(4, 2, new uint[8]);

    [Fact]
    public void PictureAt_PointInArea_GivesThePicturePixelUnderIt()
    {
        // The area starts at cell (2, 1); cells are 10 x 20 pixels, so its corner is at (20, 20). Picture pixels are 5 screen
        // pixels and the picture is scrolled by 3 x 1 pixels.
        var layer = new PictureLayer(_picture, new CellRect(2, 1, 8, 4), Scale: 5, OffsetX: 3, OffsetY: 1);

        var (x, y) = layer.PictureAt(32.5, 27.5, new CellSize(10, 20));

        Assert.Equal(5.5, x, 6);
        Assert.Equal(2.5, y, 6);
    }

    [Fact]
    public void PictureAt_AreaCorner_IsTheOffset()
    {
        var layer = new PictureLayer(_picture, new CellRect(1, 1, 4, 4), Scale: 0.5, OffsetX: -2, OffsetY: 7);

        Assert.Equal((-2.0, 7.0), layer.PictureAt(9, 16, new CellSize(9, 16)));
    }
}
