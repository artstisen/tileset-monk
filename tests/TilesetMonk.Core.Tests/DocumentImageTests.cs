namespace TilesetMonk.Tests;

public sealed class DocumentImageTests
{
    [Theory]
    [InlineData(1, false, 0.15)]
    [InlineData(3, false, 0.15)]
    [InlineData(1, true, 0.15)]
    [InlineData(4, true, 0.05)]
    [InlineData(7, true, 0.15)]
    [InlineData(8, true, 0.3)]
    [InlineData(5, true, 0.5)]
    public void Constructor_Document_MatchesThePngExport(int pixelSize, bool outline, double width)
    {
        var document = Document();
        document.Outline = new TileOutline { Visible = outline, Width = width, Color = 0xFF00FF };

        var image = new DocumentImage(document, pixelSize);
        var export = PngExporter.Render(document, new ExportOptions { PixelSize = pixelSize });

        Assert.Equal(export.Width, image.Width);
        Assert.Equal(export.Height, image.Height);
        Assert.Equal(export.Pixels.ToArray(), image.Pixels.ToArray());
    }

    [Fact]
    public void Update_CellPainted_DrawsItLikeANewPicture()
    {
        var document = Document();
        document.Outline = new TileOutline { Visible = true };
        var image = new DocumentImage(document, 7);

        document[1, 1] = new TileCell(2, 3, 0);
        var changed = image.Update(document);

        Assert.True(changed);
        Assert.Equal(new DocumentImage(document, 7).Pixels.ToArray(), image.Pixels.ToArray());
    }

    [Fact]
    public void Update_NothingChanged_ReturnsFalse()
    {
        var document = Document();
        var image = new DocumentImage(document, 2);

        Assert.False(image.Update(document));
    }

    [Fact]
    public void Update_NewPalette_DrawsEveryCell()
    {
        var document = Document();
        var image = new DocumentImage(document, 2);

        document.Palette = new Palette([0x111111, 0x222222, 0x333333, 0x444444]);
        image.Update(document);

        Assert.Equal(new DocumentImage(document, 2).Pixels.ToArray(), image.Pixels.ToArray());
    }

    [Fact]
    public void Constructor_PartOfTheCells_IsThatPartOfTheWholePicture()
    {
        var document = Document();
        var whole = new DocumentImage(document, 2);

        var part = new DocumentImage(document, 2, (1, 1, 2, 1));

        var tileset = document.Tileset;
        Assert.Equal(2 * tileset.Width * 2, part.Width);
        for (var y = 0; y < part.Height; y++)
        {
            var wholeRow = whole.Pixels.Slice(((tileset.Height * 2) + y) * whole.Width + (tileset.Width * 2), part.Width);
            Assert.Equal(wholeRow.ToArray(), part.Pixels.Slice(y * part.Width, part.Width).ToArray());
        }
    }

    [Fact]
    public void Constructor_TooLarge_Throws()
    {
        var document = new TileDocument(TestData.ExampleTiles(), TestData.FourColors(), TileDocument.MaxSize, TileDocument.MaxSize);

        Assert.Throws<ArgumentException>(() => new DocumentImage(document, 1));
    }

    [Theory]
    [InlineData(100, 50, 8, 8)]
    [InlineData(4096, 100, 8, 1)]
    [InlineData(4096, 4096, 8, 0)]
    public void PixelSizeFor_Grid_GivesTheLargestThatFits(int columns, int rows, int wanted, int expected) =>
        Assert.Equal(expected, DocumentImage.PixelSizeFor(columns, rows, TestData.ExampleTiles(), wanted));

    [Theory]
    [InlineData(0.5, 2)]
    [InlineData(0.15, 7)]
    [InlineData(0.05, 20)]
    [InlineData(0.2, 5)]
    public void PixelSizeForOutline_Width_ShowsItAtLeastOnePixelThick(double width, int expected) =>
        Assert.Equal(expected, DocumentImage.PixelSizeForOutline(width));

    // The sample document with cells in one color too, so empty, full and one-color shapes are drawn.
    private static TileDocument Document()
    {
        var document = TestData.SampleDocument();
        document[0, 0] = new TileCell(1, 2, 2);
        return document;
    }

    [Fact]
    public void Update_OtherPaletteAndOutline_DrawsWithThem()
    {
        var document = Document();
        var image = new DocumentImage(document, 7);
        var palette = new Palette([0x111111, 0x222222, 0x333333, 0x444444]);
        var outline = new TileOutline { Visible = true, Color = 0x00FF00 };

        image.Update(document, palette, outline);

        document.Palette = palette;
        document.Outline = outline;
        Assert.Equal(new DocumentImage(document, 7).Pixels.ToArray(), image.Pixels.ToArray());
    }

    [Fact]
    public void Update_PaletteWithFewerColors_Throws()
    {
        var document = Document();
        var image = new DocumentImage(document, 1);

        Assert.Throws<ArgumentException>(() => image.Update(document, new Palette([0]), document.Outline));
    }

    [Fact]
    public void Update_OutlineWidthChanged_DrawsTheNewWidth()
    {
        var document = Document();
        document.Outline = new TileOutline { Visible = true, Width = 0.1, Color = 0xFF00FF };
        var image = new DocumentImage(document, 7);
        var wider = document.Outline with { Width = 0.3 };

        image.Update(document, document.Palette, wider);

        document.Outline = wider;
        Assert.Equal(new DocumentImage(document, 7).Pixels.ToArray(), image.Pixels.ToArray());
    }

    [Fact]
    public void Update_PixelsChanged_DrawsThemOverTheTilesAndTheOutline()
    {
        var document = Document();
        document.Outline = new TileOutline { Visible = true };
        var image = new DocumentImage(document, 4);
        var before = image.Pixels.ToArray();

        document.Pixels = document.Pixels.With([(4, 6, 0x123456u)]);
        Assert.True(image.Update(document));

        for (var i = 0; i < before.Length; i++)
        {
            var (x, y) = (i % image.Width / 4, i / image.Width / 4);
            Assert.Equal((x, y) == (4, 6) ? 0x123456u : before[i], image.Pixels[i]);
        }

        Assert.False(image.Update(document));
        document.PixelsVisible = false;
        Assert.True(image.Update(document));
        Assert.Equal(before, image.Pixels.ToArray());
    }

    [Fact]
    public void Constructor_PartOfTheCells_DrawsItsPixels()
    {
        var document = Document();
        document.Pixels = document.Pixels.With([(3, 5, 0x123456u)]);

        var image = new DocumentImage(document, 1, (1, 1, 1, 1));

        Assert.Equal(0x123456u, image.Pixels[0]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void Constructor_PixelLayer_MatchesThePngExport(int pixelSize)
    {
        var document = Document();
        document.Outline = new TileOutline { Visible = true };
        document.Pixels = document.Pixels.With(Enumerable.Range(0, 40).Select(i => (i * 7 % document.Pixels.Width, i * 3 % document.Pixels.Height, (uint?)(uint)(i * 0x050301))));

        var image = new DocumentImage(document, pixelSize);

        Assert.Equal(PngExporter.Render(document, new ExportOptions { PixelSize = pixelSize }).Pixels.ToArray(), image.Pixels.ToArray());
    }

    [Fact]
    public void Update_OtherPixelLayer_IsShownInPlaceOfTheDocuments()
    {
        var document = Document();
        document.PixelsVisible = false;
        var image = new DocumentImage(document, 1);
        var before = image.Pixels.ToArray();

        Assert.True(image.Update(document, document.Palette, document.Outline, document.Pixels.With([(0, 0, 0x123456u)])));
        Assert.Equal(0x123456u, image.Pixels[0]);

        Assert.True(image.Update(document));
        Assert.Equal(before, image.Pixels.ToArray());
    }
}
