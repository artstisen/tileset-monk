namespace TilesetMonk.App.Tests;

public sealed class FramedPictureTests
{
    [Fact]
    public void Make_FrameOverTheCorner_ShowsDrawingEdgeLineAndDarkRest()
    {
        // A drawing of 4 x 3 at 0,0, and a frame of 3 x 2 at -1,-1 with a line of 1.
        uint[] drawing = [.. Enumerable.Repeat(0x808080u, 12)];

        var pixels = FramedPicture.Make(drawing, (0, 0, 4, 3), (-2, -2, 7, 6), (-1, -1, 3, 2), 1, (1, 2, 3));

        uint dark = 0x303030, drawn = 0x808080;
        Assert.Equal(
            [
                3, 3, 3, 3, 3, 2, 2,
                3, 1, 1, 1, 3, 2, 2,
                3, 1, drawn, drawn, 3, dark, 2,
                3, 3, 3, 3, 3, dark, 2,
                2, 2, dark, dark, dark, dark, 2,
                2, 2, 2, 2, 2, 2, 2,
            ],
            pixels);
    }
}
