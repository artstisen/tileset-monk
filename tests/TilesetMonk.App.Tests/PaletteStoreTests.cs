namespace TilesetMonk.App.Tests;

public sealed class PaletteStoreTests : IDisposable
{
    private static readonly Palette _a = new([0x000000, 0xFFFFFF]);
    private static readonly Palette _b = new([0x112233]);

    private readonly string _root = Directory.CreateTempSubdirectory("tmonk-palettes-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Load_NoFolder_IsNull()
    {
        Assert.Null(PaletteStore.Load(Path.Combine(_root, "none")));
    }

    [Fact]
    public void Save_ThenLoad_GivesSavedPalettesAndSelectionBackWithoutPicture()
    {
        var library = new PaletteLibrary([_a, _b], 1).WithPicture(new Palette([0x777777])).Select(1);

        PaletteStore.Save(_root, library, saved: null);
        var loaded = PaletteStore.Load(_root);

        Assert.NotNull(loaded);
        Assert.Equal(2, loaded.Count);
        Assert.Equal(_a.Colors, loaded.Sets[0].Colors);
        Assert.Equal(_b.Colors, loaded.Sets[1].Colors);
        Assert.Equal(1, loaded.Selected);
        Assert.Null(loaded.Picture);
    }

    [Fact]
    public void Save_PaletteDeleted_RemovesItsFile()
    {
        var two = new PaletteLibrary([_a, _b]);
        PaletteStore.Save(_root, two, saved: null);

        var one = two.Select(1).RemoveCurrent();
        PaletteStore.Save(_root, one, two);

        Assert.False(File.Exists(Path.Combine(_root, "02.colors")));
        Assert.Equal(1, PaletteStore.Load(_root)!.Count);
    }

    [Fact]
    public void Read_LineThatIsNoColor_Throws()
    {
        var path = Path.Combine(_root, "01.colors");
        File.WriteAllText(path, "#112233\nred\n");

        Assert.Throws<InvalidDataException>(() => PaletteStore.Read(path));
    }

    [Fact]
    public void Save_FromPictureToTheCopyAfterIt_WritesTheSelection()
    {
        var picture = new PaletteLibrary([_a, _b]).WithPicture(new Palette([0x777777]));
        PaletteStore.Save(_root, picture, saved: null);

        var copied = picture.Add(picture.Current);
        PaletteStore.Save(_root, copied, picture);

        Assert.Equal(2, PaletteStore.Load(_root)!.Selected);
    }
}
