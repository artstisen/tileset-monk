namespace TilesetMonk.Tests;

public sealed class TileGeneratorTests
{
    private static readonly string[][] _shapes =
    [
        ["#..", "#..", "#..", "#..", "#.."],
        ["###", "...", "...", "...", "..."],
        ["#..", ".#.", "..#", "...", "..."],
    ];

    [Fact]
    public void Generate_PictureMadeOfShapes_FindsThoseShapes()
    {
        var samples = PictureOf(_shapes);

        var tileset = TileGenerator.Generate(samples, 3, 5, TestData.FourColors(), 8, 2);

        Assert.Equal(0, tileset[0].Mask.SetCount);
        foreach (var rows in _shapes)
        {
            var wanted = TileMask.Parse(rows);
            Assert.Contains(tileset.Tiles, tile => Differ(tile.Mask, wanted) == 0);
        }
    }

    [Fact]
    public void Generate_FlatPicture_GivesOnlyTheEmptyTile()
    {
        var tileset = TileGenerator.Generate(new RgbImage(9, 10, 0x336699), 3, 5, TestData.FourColors(), 16, 2);

        var tile = Assert.Single(tileset.Tiles);
        Assert.Equal(0, tile.Mask.SetCount);
    }

    [Theory]
    [InlineData(16, 1)]
    [InlineData(12, 3)]
    public void Generate_Picture_KeepsCountAndVariety(int count, int variety)
    {
        var (samples, palette) = DrawnPicture();

        var tileset = TileGenerator.Generate(samples, 3, 5, palette, count, variety);

        Assert.InRange(tileset.Count, 2, count);
        for (var a = 0; a < tileset.Count; a++)
        {
            for (var b = a + 1; b < tileset.Count; b++)
            {
                Assert.True(Differ(tileset[a].Mask, tileset[b].Mask) >= variety, $"{tileset[a].Mask} and {tileset[b].Mask}");
            }
        }
    }

    [Fact]
    public void Generate_SameInput_GivesSameTileset()
    {
        var (samples, palette) = DrawnPicture();

        var first = TileGenerator.Generate(samples, 3, 5, palette, 16, 2);
        var second = TileGenerator.Generate(samples, 3, 5, palette, 16, 2);

        Assert.Equal(first.Tiles, second.Tiles);
    }

    [Fact]
    public void Generate_Picture_FitsBetterThanExampleTiles()
    {
        var (samples, palette) = DrawnPicture();

        var generated = TileGenerator.Generate(samples, 3, 5, palette, 8, 2);

        Assert.True(ErrorOf(samples, generated, palette) < ErrorOf(samples, TestData.ExampleTiles(), palette));
    }

    [Fact]
    public void Generate_SamplesNotWholeCells_Throws() =>
        Assert.Throws<ArgumentException>(() => TileGenerator.Generate(new RgbImage(10, 10), 3, 5, TestData.FourColors(), 8, 2));

    private static RgbImage PictureOf(string[][] shapes)
    {
        var picture = new RgbImage(shapes.Length * 3 * 2, 5);
        for (var s = 0; s < shapes.Length * 2; s++)
        {
            var mask = TileMask.Parse(shapes[s % shapes.Length]);
            for (var y = 0; y < 5; y++)
            {
                for (var x = 0; x < 3; x++)
                {
                    picture[(s * 3) + x, y] = mask[x, y] ? 0x101010u : 0xF0F0E0u;
                }
            }
        }

        return picture;
    }

    private static (RgbImage Samples, Palette Palette) DrawnPicture()
    {
        var picture = TestData.Picture();
        var tiles = TestData.ExampleTiles();
        var samples = TileConverter.Samples(picture, tiles, new ConversionOptions { Columns = 40 });
        return (samples, PaletteFitter.Fit(samples.Pixels, 16));
    }

    // Pixels apart, a shape and its inverse counting as one.
    private static int Differ(TileMask a, TileMask b)
    {
        var differ = 0;
        for (var i = 0; i < a.Width * a.Height; i++)
        {
            differ += a.IsSet(i) != b.IsSet(i) ? 1 : 0;
        }

        return Math.Min(differ, (a.Width * a.Height) - differ);
    }

    private static long ErrorOf(RgbImage samples, Tileset tileset, Palette palette)
    {
        var document = TileConverter.Convert(samples, tileset, new ConversionOptions { Columns = samples.Width / 3, Rows = samples.Height / 5, Palette = palette });
        var rendered = PngExporter.Render(document, new ExportOptions { PixelSize = 1 });
        long error = 0;
        for (var i = 0; i < samples.Pixels.Length; i++)
        {
            error += ColorMath.Distance(samples.Pixels[i], rendered.Pixels[i]);
        }

        return error;
    }
}
