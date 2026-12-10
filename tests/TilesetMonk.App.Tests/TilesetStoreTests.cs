namespace TilesetMonk.App.Tests;

public sealed class TilesetStoreTests : IDisposable
{
    private static readonly Tileset _a = new([new Tile("a", TileMask.Parse("#.", ".#"))]);
    private static readonly Tileset _b = new([new Tile("b", TileMask.Parse("..", "##"))]);

    private readonly string _root = Directory.CreateTempSubdirectory("tmonk-tilesets-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Load_NoFolder_IsNull()
    {
        Assert.Null(TilesetStore.Load(Path.Combine(_root, "none")));
    }

    [Fact]
    public void Save_ThenLoad_GivesTilesetsAndSelectionBack()
    {
        TilesetStore.Save(_root, new TilesetLibrary([_a, _b], 1), saved: null);

        var loaded = TilesetStore.Load(_root);

        Assert.NotNull(loaded);
        Assert.Equal(2, loaded.Count);
        Assert.Equal(1, loaded.Selected);
        Assert.Equal(_b[0], loaded.Sets[1][0]);
    }

    [Fact]
    public void Save_TilesetNotChanged_IsNotWrittenAgain()
    {
        var library = new TilesetLibrary([_a, _b]);
        TilesetStore.Save(_root, library, saved: null);
        File.Delete(Path.Combine(_root, "01.tiles"));

        TilesetStore.Save(_root, library.ReplaceCurrent(_b).Select(1).ReplaceCurrent(_a), library);

        Assert.True(File.Exists(Path.Combine(_root, "01.tiles")));
        var unchanged = new TilesetLibrary([_a, _b]);
        File.Delete(Path.Combine(_root, "02.tiles"));
        TilesetStore.Save(_root, unchanged.Select(1), unchanged);
        Assert.False(File.Exists(Path.Combine(_root, "02.tiles")));
    }

    [Fact]
    public void Save_FewerTilesets_DeletesFilesOfThoseGone()
    {
        var two = new TilesetLibrary([_a, _b], 1);
        TilesetStore.Save(_root, two, saved: null);

        TilesetStore.Save(_root, two.RemoveCurrent(), two);

        Assert.False(File.Exists(Path.Combine(_root, "02.tiles")));
        Assert.Equal(1, TilesetStore.Load(_root)!.Count);
    }
}
