namespace TilesetMonk.Tests;

public sealed class TileImagesTests
{
    [Fact]
    public void ReadMask_BlackOnWhite_SetsBlackPixels()
    {
        var mask = TileImages.ReadMask(TestData.File("tile-example1.png"));

        Assert.Equal(TileMask.Parse("#.#", ".#.", "#.#", ".#.", "#.#"), mask);
    }

    [Fact]
    public void ReadMask_BlackOnTransparent_TreatsTransparentAsClear()
    {
        var mask = TileImages.ReadMask(TestData.File("tile-example4.png"));

        Assert.Equal(TileMask.Parse(".##", "###", "...", "###", "##."), mask);
    }

    [Fact]
    public void ReadFolder_ExampleTiles_ReadsAllInNameOrder()
    {
        var tiles = TestData.ExampleTiles();

        Assert.Equal(8, tiles.Count);
        Assert.Equal(3, tiles.Width);
        Assert.Equal(5, tiles.Height);
        Assert.Equal([.. Enumerable.Range(1, 8).Select(i => $"tile-example{i}")], tiles.Tiles.Select(t => t.Name));
    }

    [Fact]
    public void ReadMask_NotAPicture_ThrowsInvalidData()
    {
        using var stream = new MemoryStream("not a picture"u8.ToArray());

        Assert.Throws<InvalidDataException>(() => TileImages.ReadMask(stream));
    }

    [Fact]
    public void ReadFolder_UpperCaseExtension_FindsTheTiles()
    {
        var folder = Directory.CreateTempSubdirectory("tmonk-tiles-").FullName;
        try
        {
            File.Copy(TestData.File("tile-example1.png"), Path.Combine(folder, "TILE1.PNG"));

            var tileset = TileImages.ReadFolder(folder);

            Assert.Equal(1, tileset.Count);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
