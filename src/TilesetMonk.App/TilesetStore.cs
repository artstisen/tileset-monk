namespace TilesetMonk.App;

/// <summary>
/// Keeps the tileset library in a folder (<c>data/tilesets</c>): one <c>.tiles</c> file a tileset, numbered in order
/// (<c>01.tiles</c>, <c>02.tiles</c>, ...), and the number of the selected one in <c>selected.txt</c>. Files are written with
/// <see cref="SafeFile"/>, and only the tilesets that changed since the last save.
/// </summary>
public static class TilesetStore
{
    /// <summary>The folder of the library, in the data folder.</summary>
    public const string FolderName = "tilesets";

    private const string Extension = ".tiles";

    /// <summary>The library in <paramref name="folder"/>, or null when the folder holds no tilesets.</summary>
    /// <exception cref="InvalidDataException">A tileset file is not valid.</exception>
    public static TilesetLibrary? Load(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        var sets = NumberedFiles.ReadAll(folder, TilesetLibrary.MaxSets, Extension, ProjectFile.LoadTileset);
        return sets.Count == 0 ? null : new TilesetLibrary(sets, NumberedFiles.ReadSelected(folder));
    }

    /// <summary>
    /// Saves <paramref name="library"/> to <paramref name="folder"/>: the tilesets that are not the same objects as in
    /// <paramref name="saved"/> (all of them when it is null), the selected number, and no files for tilesets that are gone.
    /// </summary>
    public static void Save(string folder, TilesetLibrary library, TilesetLibrary? saved)
    {
        ArgumentNullException.ThrowIfNull(library);
        Directory.CreateDirectory(folder);
        for (var i = 0; i < library.Count; i++)
        {
            if (saved is null || i >= saved.Count || !ReferenceEquals(saved.Sets[i], library.Sets[i]))
            {
                ProjectFile.SaveTileset(library.Sets[i], NumberedFiles.FileFor(folder, i + 1, Extension));
            }
        }

        NumberedFiles.DeleteAfter(folder, library.Count, TilesetLibrary.MaxSets, Extension);
        if (saved is null || saved.Selected != library.Selected)
        {
            NumberedFiles.WriteSelected(folder, library.Selected);
        }
    }
}
