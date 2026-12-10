namespace TilesetMonk.App.Tests;

public sealed class TilesetLibraryTests
{
    private static readonly Tileset _a = new([new Tile("a", TileMask.Parse("#"))]);
    private static readonly Tileset _b = new([new Tile("b", TileMask.Parse("."))]);

    [Fact]
    public void Step_PastEitherEnd_GoesRound()
    {
        var library = new TilesetLibrary([_a, _b]);

        Assert.Equal(1, library.Step(-1).Selected);
        Assert.Equal(0, library.Step(1).Step(1).Selected);
    }

    [Fact]
    public void Add_Tileset_AppendsAndSelectsIt()
    {
        var library = new TilesetLibrary([_a]).Add(_b);

        Assert.Equal(2, library.Count);
        Assert.Same(_b, library.Current);
    }

    [Fact]
    public void RemoveCurrent_LastInList_SelectsNewLast()
    {
        var library = new TilesetLibrary([_a, _b], 1).RemoveCurrent();

        Assert.Same(_a, library.Current);
        Assert.Equal(1, library.Count);
    }

    [Fact]
    public void RemoveCurrent_OnlyTileset_Throws() =>
        Assert.Throws<InvalidOperationException>(() => new TilesetLibrary([_a]).RemoveCurrent());

    [Fact]
    public void Add_Full_Throws()
    {
        var library = new TilesetLibrary(Enumerable.Repeat(_a, TilesetLibrary.MaxSets));

        Assert.Throws<InvalidOperationException>(() => library.Add(_b));
    }

    [Fact]
    public void ReplaceCurrent_KeepsOthersAndSelection()
    {
        var library = new TilesetLibrary([_a, _a], 1).ReplaceCurrent(_b);

        Assert.Same(_a, library.Sets[0]);
        Assert.Same(_b, library.Sets[1]);
        Assert.Equal(1, library.Selected);
    }

    [Fact]
    public void Ids_AddReplaceAndRemove_KeepEachTilesetsId()
    {
        var library = new TilesetLibrary([_a]);
        var first = library.CurrentId;

        var added = library.Add(_a);
        var replaced = added.ReplaceCurrent(_b);
        var removed = replaced.Select(0).RemoveCurrent();

        Assert.NotEqual(first, added.CurrentId);
        Assert.Equal(added.Ids, replaced.Ids);
        Assert.Equal([added.CurrentId], removed.Ids);
    }
}
