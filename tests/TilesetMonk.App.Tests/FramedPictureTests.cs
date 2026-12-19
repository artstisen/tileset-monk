namespace TilesetMonk.App.Tests;

public sealed class FramedPictureTests
{
    [Fact]
    public void Make_FrameOverTheCorner_ShowsDrawingEdgeLineAndDarkRest()
    {
        // A drawing of 4 x 3 at 0,0, and a frame of 3 x 2 at -1,-1 with a line of 1.
        uint[] drawing = [.. Enumerable.Repeat(0x808080u, 12)];

        var pixels = FramedPicture.Make(drawing, (0, 0, 4, 3), 1, (-2, -2, 7, 6), 1, (-1, -1, 3, 2), 1, centerLines: false, (1, 2, 3));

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

    [Fact]
    public void Make_CenterLines_CrossInTheMiddleAndLetTheColorShow()
    {
        // A drawing of 2 x 1, dark and light, enlarged 3 times: the frame around all of it is 6 x 3.
        var pixels = FramedPicture.Make([0x202020, 0xE0E0E0], (0, 0, 2, 1), 3, (0, 0, 6, 3), 1, (0, 0, 6, 3), 1, centerLines: true, (1, 2, 3));

        uint dark = 0x202020, light = 0xE0E0E0, onDark = 0x909090, onLight = 0x707070;
        Assert.Equal(
            [
                dark, dark, onDark, light, light, light,
                onDark, onDark, onDark, onLight, onLight, onLight,
                dark, dark, onDark, light, light, light,
            ],
            pixels);
    }

    [Fact]
    public void Make_DrawingBeforeTheCorner_IsEnlargedInItsPlace()
    {
        // A pixel at -1 covers picture pixels -2 and -1.
        var pixels = FramedPicture.Make([0x111111], (-1, 0, 1, 1), 2, (-3, 0, 4, 1), 1, (-3, 0, 4, 2), 1, centerLines: false, (9, 2, 3));

        Assert.Equal([9u, 0x111111, 0x111111, 9], pixels);
    }

    [Fact]
    public void Make_Shrunk_TakesOnePixelOfSoMany()
    {
        var area = (0, 0, 5, 2);

        var pixels = FramedPicture.Make([10, 11, 12, 13, 14, 20, 21, 22, 23, 24], (0, 0, 5, 2), 1, area, 2, (0, 0, 5, 2), 1, centerLines: false, (1, 2, 3));

        Assert.Equal((3, 1), FramedPicture.SizeOf(area, 2));
        Assert.Equal([10u, 12, 14], pixels);
    }
}
