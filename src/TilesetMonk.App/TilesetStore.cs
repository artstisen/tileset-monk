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

        var (sets, selected) = NumberedFiles.ReadAll(folder, TilesetLibrary.MaxSets, Extension, ProjectFile.LoadTileset);
        return sets.Count == 0 ? null : new TilesetLibrary(sets, selected);
    }

    /// <summary>
    /// Saves <paramref name="library"/> to <paramref name="folder"/>: the tilesets that are not the same objects as in
    /// <paramref name="saved"/> (all of them when it is null), the selected number, and no files for tilesets that are gone.
    /// </summary>
    /// <param name="folder">The folder of the library.</param>
    /// <param name="library">The tilesets.</param>
    /// <param name="saved">The library the files hold, or null when that is not known.</param>
    /// <param name="numbers">
    /// The numbers of the files this program read or wrote, kept between saves; null for those of a library just read.
    /// </param>
    public static void Save(string folder, TilesetLibrary library, TilesetLibrary? saved, List<int>? numbers = null)
    {
        ArgumentNullException.ThrowIfNull(library);
        Directory.CreateDirectory(folder);
        numbers ??= NumberedFiles.NumbersOf(saved?.Count ?? 0);
        var before = numbers.ToArray();
        NumberedFiles.SaveAll(folder, library.Sets, saved?.Sets ?? [], numbers, TilesetLibrary.MaxSets, Extension, ProjectFile.SaveTileset);
        if (saved is null || before[saved.Selected] != numbers[library.Selected])
        {
            NumberedFiles.WriteSelected(folder, numbers[library.Selected]);
        }
    }
}
