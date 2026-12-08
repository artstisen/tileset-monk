namespace TilesetMonk.Tests;

public class TilesetTests
{
    [Fact]
    public void Constructor_TilesOfDifferentSizes_Throws() =>
        Assert.Throws<ArgumentException>(() => new Tileset([new Tile("a", TileMask.Parse("#")), new Tile("b", TileMask.Parse("##"))]));

    [Fact]
    public void Constructor_NoTiles_Throws() =>
        Assert.Throws<ArgumentException>(() => new Tileset([]));

    [Fact]
    public void Replace_Index_ReturnsTilesetWithNewTile()
    {
        var tiles = TestData.ExampleTiles();
        var tile = new Tile("solid", TileMask.Parse("###", "###", "###", "###", "###"));

        var changed = tiles.Replace(2, tile);

        Assert.Same(tile, changed[2]);
        Assert.Equal("tile-example3", tiles[2].Name);
    }

    [Fact]
    public void Add_Tile_AppendsIt()
    {
        var tiles = TestData.ExampleTiles();

        var changed = tiles.Add(new Tile("empty", TileMask.Parse("...", "...", "...", "...", "...")));

        Assert.Equal(9, changed.Count);
        Assert.Equal("empty", changed[8].Name);
    }

    [Fact]
    public void Clone_ThenChangeCell_LeavesOriginal()
    {
        var document = TestData.SampleDocument();

        var copy = document.Clone();
        copy[0, 0] = new TileCell(7, 3, 3);

        Assert.Equal(new TileCell(0, 1, 0), document[0, 0]);
        Assert.Equal(new TileCell(7, 3, 3), copy[0, 0]);
    }
}
