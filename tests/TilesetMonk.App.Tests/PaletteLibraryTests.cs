namespace TilesetMonk.App.Tests;

public sealed class PaletteLibraryTests
{
    private static readonly Palette _a = new([0x000000, 0xFFFFFF]);
    private static readonly Palette _b = new([0x112233]);
    private static readonly Palette _c = new([0x445566]);

    [Fact]
    public void WithPicture_FirstTime_AddsItAtTheEndAndSelectsIt()
    {
        var library = new PaletteLibrary([_a]).WithPicture(_b);

        Assert.Equal(2, library.Count);
        Assert.Equal(1, library.Picture);
        Assert.True(library.PictureSelected);
        Assert.Equal([_a], library.Saved);
    }

    [Fact]
    public void WithPicture_Again_ReplacesItAndKeepsItsId()
    {
        var first = new PaletteLibrary([_a]).WithPicture(_b).Select(0);

        var second = first.WithPicture(_c);

        Assert.Equal(2, second.Count);
        Assert.Same(_c, second.Current);
        Assert.Equal(first.Ids, second.Ids);
    }

    [Fact]
    public void RemoveCurrent_PicturePalette_LeavesNoPicture()
    {
        var library = new PaletteLibrary([_a]).WithPicture(_b).RemoveCurrent();

        Assert.Null(library.Picture);
        Assert.Equal(1, library.Count);
    }

    [Fact]
    public void RemoveCurrent_SavedPaletteBeforePicture_MovesPictureIndex()
    {
        var library = new PaletteLibrary([_a, _c]).WithPicture(_b).Select(0).RemoveCurrent();

        Assert.Equal(1, library.Picture);
        Assert.Same(_b, library.Sets[1]);
    }

    [Fact]
    public void Add_CopyOfPicture_IsSavedPaletteWithNewId()
    {
        var picture = new PaletteLibrary([_a]).WithPicture(_b);

        var added = picture.Add(picture.Current);

        Assert.Equal(1, added.Picture);
        Assert.False(added.PictureSelected);
        Assert.NotEqual(picture.CurrentId, added.CurrentId);
        Assert.Equal([_a, _b], added.Saved);
    }

    [Fact]
    public void WithoutPicture_PictureSelected_RemovesItAndSelectsASavedPalette()
    {
        var library = new PaletteLibrary([_a, _b]).WithPicture(_c);

        var cleared = library.WithoutPicture();

        Assert.Equal([_a, _b], cleared.Sets);
        Assert.Null(cleared.Picture);
        Assert.Equal(1, cleared.Selected);
    }

    [Fact]
    public void WithoutPicture_NoPicture_IsTheSameLibrary()
    {
        var library = new PaletteLibrary([_a, _b], 1);

        Assert.Same(library, library.WithoutPicture());
    }

    [Fact]
    public void WithoutPicture_OnlyThePicture_GivesTheBuiltInPalette()
    {
        var library = new PaletteLibrary([_a]).WithPicture(_b).Select(0).RemoveCurrent();

        var cleared = library.WithoutPicture();

        Assert.True(library.PictureSelected);
        Assert.Equal(1, cleared.Count);
        Assert.Null(cleared.Picture);
        Assert.NotSame(_b, cleared.Current);
    }
}
