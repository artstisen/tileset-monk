namespace TilesetMonk.Tests;

public sealed class TilesetTests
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
    public void Remove_Index_LeavesTheOthersInOrder()
    {
        var tiles = TestData.ExampleTiles();

        var changed = tiles.Remove(1);

        Assert.Equal(tiles.Count - 1, changed.Count);
        Assert.Equal([tiles[0], .. tiles.Tiles.Skip(2)], changed.Tiles);
    }

    [Fact]
    public void Remove_OnlyTile_ThrowsInvalidOperation() =>
        Assert.Throws<InvalidOperationException>(() => new Tileset([TestData.ExampleTiles()[0]]).Remove(0));

    [Theory]
    [InlineData(0, 3)]
    [InlineData(3, 0)]
    [InlineData(2, 2)]
    public void Move_Tile_TakesTheNewPlaceAndTheOthersShift(int from, int to)
    {
        var tiles = TestData.ExampleTiles();
        var expected = tiles.Tiles.ToList();
        var tile = expected[from];
        expected.RemoveAt(from);
        expected.Insert(to, tile);

        Assert.Equal(expected, tiles.Move(from, to).Tiles);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 8)]
    public void Move_IndexOutOfRange_ThrowsArgumentOutOfRange(int from, int to) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => TestData.ExampleTiles().Move(from, to));
}
