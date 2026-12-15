namespace TilesetMonk.Tests;

public sealed class TileConverterTests
{
    [Theory]
    [InlineData(1920, 1080, 120, 41)]
    [InlineData(300, 500, 10, 10)]
    [InlineData(1000, 1, 10, 1)]
    public void RowsFor_Picture_KeepsProportionsWithSquarePixels(int width, int height, int columns, int expected) =>
        Assert.Equal(expected, TileConverter.RowsFor(width, height, columns, TestData.ExampleTiles()));

    [Fact]
    public void Convert_PictureMadeOfTiles_ReproducesIt()
    {
        var original = TestData.SampleDocument();
        var picture = PngExporter.Render(original, new ExportOptions { PixelSize = 4 });

        var converted = TileConverter.Convert(
            picture,
            original.Tileset,
            new ConversionOptions { Columns = original.Columns, Rows = original.Rows, Palette = original.Palette });

        Assert.Equal(picture.Pixels.ToArray(), PngExporter.Render(converted, new ExportOptions { PixelSize = 4 }).Pixels.ToArray());
    }

    [Fact]
    public void Samples_Grid_IsTileSizeACell()
    {
        var picture = new RgbImage(300, 500, 0x808080);

        var samples = TileConverter.Samples(picture, TestData.ExampleTiles(), new ConversionOptions { Columns = 10 });

        Assert.Equal(30, samples.Width);
        Assert.Equal(50, samples.Height);
    }

    [Fact]
    public void Samples_Preprocessing_ChangesThem()
    {
        var picture = new RgbImage(30, 50, 0x606060);
        var tiles = TestData.ExampleTiles();

        var plain = TileConverter.Samples(picture, tiles, new ConversionOptions { Columns = 10 });
        var lighter = TileConverter.Samples(picture, tiles, new ConversionOptions { Columns = 10, Preprocessing = new Preprocessing(Mid: 50) });

        Assert.True(ColorMath.ToOklch(lighter.Pixels[0]).L > ColorMath.ToOklch(plain.Pixels[0]).L);
    }

    [Fact]
    public void Convert_NoRows_TakesRowsFromProportions()
    {
        var picture = new RgbImage(300, 500, 0x808080);
        var tiles = TestData.ExampleTiles();

        var document = TileConverter.Convert(picture, tiles, new ConversionOptions { Columns = 10 });

        Assert.Equal(10, document.Columns);
        Assert.Equal(10, document.Rows);
    }

    [Fact]
    public void Convert_FlatPicture_UsesOneColorForBothSides()
    {
        var picture = new RgbImage(30, 50, 0x336699);

        var document = TileConverter.Convert(picture, TestData.ExampleTiles(), new ConversionOptions { Columns = 2 });

        Assert.All(document.Cells.ToArray(), cell => Assert.Equal(0x336699u, document.Palette[cell.Foreground]));
        Assert.All(document.Cells.ToArray(), cell => Assert.Equal(cell.Foreground, cell.Background));
    }

    [Fact]
    public void FitCell_SamplesShowingATile_PicksThatTileAndColors()
    {
        var tiles = TestData.ExampleTiles();
        var palette = TestData.FourColors();
        var mask = tiles[5].Mask;
        var samples = new uint[15];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = mask.IsSet(i) ? palette[2] : palette[3];
        }

        var cell = TileConverter.FitCell(samples, tiles, palette);

        Assert.Equal(new TileCell(5, 2, 3), cell);
    }

    [Fact]
    public void Convert_MosaicPicture_FillsGridWithinPaletteSize()
    {
        var picture = ImageFile.Load(TestData.File("mosaic.png"));
        var tiles = TestData.ExampleTiles();

        var document = TileConverter.Convert(picture, tiles, new ConversionOptions { Columns = 120, PaletteSize = 24 });

        Assert.Equal(TileConverter.RowsFor(picture.Width, picture.Height, 120, tiles), document.Rows);
        Assert.InRange(document.Palette.Count, 2, 24);
        Assert.True(document.Cells.ToArray().Select(c => c.Tile).Distinct().Count() > 4, "Expected a mix of tiles.");
    }

    [Fact]
    public void Convert_FlatAreaWithoutEmptyTile_ShowsShapesInTwoColors()
    {
        // Half the picture dark, half light, so the palette has two colors; every example tile has a shape.
        var picture = new RgbImage(60, 50, 0x202020);
        for (var y = 0; y < 50; y++)
        {
            for (var x = 30; x < 60; x++)
            {
                picture[x, y] = 0xE0E0E0;
            }
        }

        var document = TileConverter.Convert(picture, TestData.ExampleTiles(), new ConversionOptions { Columns = 4, PaletteSize = 2 });

        Assert.All(document.Cells.ToArray(), cell => Assert.NotEqual(document.Palette[cell.Foreground], document.Palette[cell.Background]));
    }

    [Fact]
    public void Convert_FlatAreaWithEmptyTile_UsesEmptyTile()
    {
        var picture = new RgbImage(60, 50, 0x202020);
        picture[59, 49] = 0xE0E0E0;
        var tiles = TestData.ExampleTiles().Add(new Tile("empty", TileMask.Parse("...", "...", "...", "...", "...")));

        var document = TileConverter.Convert(picture, tiles, new ConversionOptions { Columns = 4, PaletteSize = 2 });

        Assert.Equal(8, document[0, 0].Tile);
    }

    [Fact]
    public void Samples_GridTooLarge_ThrowsArgumentException()
    {
        var picture = new RgbImage(100, 100, 0x808080);

        var error = Assert.Throws<ArgumentException>(
            () => TileConverter.Samples(picture, TestData.ExampleTiles(), new ConversionOptions { Columns = TileDocument.MaxSize, Rows = TileDocument.MaxSize }));

        Assert.Contains("samples", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Convert_TileCount_UsesOnlyTheFirstTilesAndKeepsTheTileset()
    {
        var picture = PngExporter.Render(TestData.SampleDocument(), new ExportOptions { PixelSize = 4 });
        var tiles = TestData.ExampleTiles();

        var document = TileConverter.Convert(picture, tiles, new ConversionOptions { Columns = 8, PaletteSize = 4, TileCount = 3 });

        Assert.Same(tiles, document.Tileset);
        Assert.All(document.Cells.ToArray(), cell => Assert.True(cell.Tile < 3));
    }

    [Fact]
    public void Convert_TileCountZero_ThrowsArgumentOutOfRange()
    {
        var picture = new RgbImage(30, 50, 0x808080);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => TileConverter.Convert(picture, TestData.ExampleTiles(), new ConversionOptions { Columns = 2, TileCount = 0 }));
    }

    [Fact]
    public void Convert_TileCountAboveTheTileset_UsesAllTiles()
    {
        var picture = PngExporter.Render(TestData.SampleDocument(), new ExportOptions { PixelSize = 4 });
        var tiles = TestData.ExampleTiles();
        var options = new ConversionOptions { Columns = 8, PaletteSize = 4 };

        var limited = TileConverter.Convert(picture, tiles, options with { TileCount = 200 });

        Assert.Equal(TileConverter.Convert(picture, tiles, options).Cells.ToArray(), limited.Cells.ToArray());
    }
}
