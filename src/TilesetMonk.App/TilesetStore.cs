using System.Globalization;
using System.Text;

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

    private const string SelectedFile = "selected.txt";

    /// <summary>The library in <paramref name="folder"/>, or null when the folder holds no tilesets.</summary>
    /// <exception cref="InvalidDataException">A tileset file is not valid.</exception>
    public static TilesetLibrary? Load(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        var sets = Enumerable.Range(1, TilesetLibrary.MaxSets)
            .Select(position => FileFor(folder, position))
            .TakeWhile(File.Exists)
            .Select(ProjectFile.LoadTileset)
            .ToList();
        if (sets.Count == 0)
        {
            return null;
        }

        var selectedPath = Path.Combine(folder, SelectedFile);
        var selected = File.Exists(selectedPath)
            && int.TryParse(File.ReadAllText(selectedPath, Encoding.UTF8).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? number - 1
                : 0;
        return new TilesetLibrary(sets, selected);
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
                ProjectFile.SaveTileset(library.Sets[i], FileFor(folder, i + 1));
            }
        }

        // Files after the last tileset belong to tilesets that were deleted (the numbers stay in order without gaps).
        for (var number = library.Count + 1; number <= TilesetLibrary.MaxSets && File.Exists(FileFor(folder, number)); number++)
        {
            File.Delete(FileFor(folder, number));
        }

        if (saved is null || saved.Selected != library.Selected)
        {
            var text = Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{library.Selected + 1}\n"));
            SafeFile.Write(Path.Combine(folder, SelectedFile), stream => stream.Write(text));
        }
    }

    private static string FileFor(string folder, int number) =>
        Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{number:00}.tiles"));
}
