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

    [Theory]
    [InlineData(PixelStyle.Square)]
    [InlineData(PixelStyle.Gap)]
    [InlineData(PixelStyle.Rounded)]
    public void Render_PixelLayer_ReplacesThePixelUnderItAndNothingElse(PixelStyle style)
    {
        var document = TestData.SampleDocument();
        document.Outline = new TileOutline { Visible = true };
        var options = new ExportOptions { PixelSize = 8, Style = style, Gap = 0.25 };
        var before = PngExporter.Render(document, options);

        document.Pixels = document.Pixels.With([(4, 6, 0xFF00FFu)]);
        var after = PngExporter.Render(document, options);

        Assert.Equal(0xFF00FFu, after[36, 52]);
        Assert.Equal(style == PixelStyle.Square ? 0xFF00FFu : options.GroutColor, after[32, 48]);
        for (var i = 0; i < after.Pixels.Length; i++)
        {
            var (x, y) = (i % after.Width / 8, i / after.Width / 8);
            Assert.True((x, y) == (4, 6) || after.Pixels[i] == before.Pixels[i], $"Pixel {x},{y} changed.");
        }

        document.PixelsVisible = false;
        Assert.Equal(before.Pixels.ToArray(), PngExporter.Render(document, options).Pixels.ToArray());
    }

    [Theory]
    [InlineData(PixelStyle.Square)]
    [InlineData(PixelStyle.Gap)]
    [InlineData(PixelStyle.Rounded)]
    public void Render_ExactSize_CentersTheDrawingAndFillsTheEdges(PixelStyle style)
    {
        // 8 x 2 cells are 24 x 10 tile pixels: 4 output pixels each fit in 101 x 60, with edges of 2 and 10.
        var document = TestData.SampleDocument();
        document.Pixels = document.Pixels.With([(0, 0, 0xFF00FFu)]);
        var options = new ExportOptions { Style = style, PixelSize = 4 };
        var plain = PngExporter.Render(document, options);

        var sized = PngExporter.Render(document, options with { PixelSize = 8, Size = (101, 60), EdgeColor = 0x123456 });

        Assert.Equal((101, 60), (sized.Width, sized.Height));
        for (var y = 0; y < 60; y++)
        {
            for (var x = 0; x < 101; x++)
            {
                var inside = x >= 2 && x < 98 && y >= 10 && y < 50;
                Assert.Equal(inside ? plain[x - 2, y - 10] : 0x123456u, sized[x, y]);
            }
        }
    }

    [Fact]
    public void Render_ExactSizeWithoutEdgeColor_UsesTheMostUsedBackgroundOrTheGrout()
    {
        var document = TestData.SampleDocument();
        document[0, 0] = new TileCell(0, 1, 2);

        Assert.Equal(document.Palette[2], PngExporter.Render(document, new ExportOptions { Size = (100, 100) })[0, 0]);
        Assert.Equal(0x050505u, PngExporter.Render(document, new ExportOptions { Size = (100, 100), Style = PixelStyle.Gap, GroutColor = 0x050505 })[0, 0]);
    }

    [Theory]
    [InlineData(23, 100)]
    [InlineData(0, 100)]
    [InlineData(100, 40000)]
    public void Render_ExactSizeTooSmallOrOutOfRange_Throws(int width, int height) =>
        Assert.Throws<ArgumentException>(() => PngExporter.Render(TestData.SampleDocument(), new ExportOptions { Size = (width, height) }));
}
