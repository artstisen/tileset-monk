namespace TilesetMonk.Tests;

public sealed class PngExporterTests
{
    [Fact]
    public void Render_SquareStyle_PaintsTilePixelsInCellColors()
    {
        var document = TestData.SampleDocument();

        var image = PngExporter.Render(document, new ExportOptions { PixelSize = 2 });

        Assert.Equal(48, image.Width);
        Assert.Equal(20, image.Height);
        Assert.Equal(0xC08040u, image[0, 0]);
        Assert.Equal(0x101010u, image[2, 0]);
        Assert.Equal(0xF0F0E0u, image[1, 10]);
        Assert.Equal(0x40A060u, image[3, 11]);
    }

    [Fact]
    public void Render_GapStyle_LeavesGroutBetweenPixels()
    {
        var options = new ExportOptions { PixelSize = 10, Style = PixelStyle.Gap, Gap = 0.2, GroutColor = 0x000001 };

        var image = PngExporter.Render(TestData.SampleDocument(), options);

        Assert.Equal(0x000001u, image[0, 0]);
        Assert.Equal(0xC08040u, image[5, 5]);
        Assert.Equal(0x000001u, image[10, 5]);
    }

    [Fact]
    public void Render_TooLarge_Throws()
    {
        var tiles = TestData.ExampleTiles();
        var document = new TileDocument(tiles, TestData.FourColors(), 4000, 10);

        Assert.Throws<ArgumentException>(() => PngExporter.Render(document, new ExportOptions { PixelSize = 4 }));
    }

    [Fact]
    public void Render_OutlineOn_DrawsLineInsideEdgeOfSetPixels()
    {
        var document = TestData.SampleDocument();
        document.Outline = new TileOutline { Visible = true, Color = 0x000002, Width = 0.25 };

        var image = PngExporter.Render(document, new ExportOptions { PixelSize = 8 });

        // Tile 0 (checker) at cell 0,0: pixel 0,0 is set, so its edge is outline and its middle keeps the fill.
        Assert.Equal(0x000002u, image[0, 0]);
        Assert.Equal(0x000002u, image[7, 4]);
        Assert.Equal(0xC08040u, image[4, 4]);
        // Pixel 1,0 is clear: no outline inside it.
        Assert.Equal(0x101010u, image[12, 4]);
    }

    [Fact]
    public void Render_OutlineOnCellInOneColor_StillOutlinesShape()
    {
        var document = TestData.SampleDocument();
        document[0, 0] = new TileCell(0, 0, 0);
        document.Outline = new TileOutline { Visible = true, Color = 0x000002, Width = 0.25 };

        var image = PngExporter.Render(document, new ExportOptions { PixelSize = 8 });

        // Tile 0 (checker): set pixel 0,0 gets its edge outlined, though the cell is in one color.
        Assert.Equal(0x000002u, image[0, 0]);
        Assert.Equal(0x101010u, image[4, 4]);
    }
}
