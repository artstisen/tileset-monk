using System.Text;

namespace TilesetMonk.App;

/// <summary>
/// Keeps the saved palettes in a folder (<c>data/palettes</c>): one <c>.colors</c> file a palette, numbered in order
/// (<c>01.colors</c>, <c>02.colors</c>, ...), with one <c>#rrggbb</c> color a line, and the number of the selected one in
/// <c>selected.txt</c>. The picture palette is not saved. Files are written with <see cref="SafeFile"/>, and only the palettes
/// that changed since the last save.
/// </summary>
public static class PaletteStore
{
    /// <summary>The folder of the palettes, in the data folder.</summary>
    public const string FolderName = "palettes";

    private const string Extension = ".colors";

    /// <summary>The saved palettes in <paramref name="folder"/>, or null when the folder holds none.</summary>
    /// <exception cref="InvalidDataException">A palette file is not valid.</exception>
    public static PaletteLibrary? Load(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        var (sets, selected) = NumberedFiles.ReadAll(folder, PaletteLibrary.MaxSets, Extension, Read);
        return sets.Count == 0 ? null : new PaletteLibrary(sets, selected);
    }

    /// <summary>
    /// Saves the saved palettes of <paramref name="library"/> (<see cref="PaletteLibrary.Saved"/>) to <paramref name="folder"/>: the
    /// palettes that are not the same objects as in <paramref name="saved"/> (all of them when it is null), the selected number
    /// when a saved palette is selected, and no files for palettes that are gone.
    /// </summary>
    /// <param name="folder">The folder of the palettes.</param>
    /// <param name="library">The palettes.</param>
    /// <param name="saved">The library the files hold, or null when that is not known.</param>
    /// <param name="numbers">
    /// The numbers of the files this program read or wrote, kept between saves; null for those of a library just read.
    /// </param>
    public static void Save(string folder, PaletteLibrary library, PaletteLibrary? saved, List<int>? numbers = null)
    {
        ArgumentNullException.ThrowIfNull(library);
        Directory.CreateDirectory(folder);
        numbers ??= NumberedFiles.NumbersOf(saved?.SavedCount ?? 0);
        NumberedFiles.SaveAll(folder, [.. library.Saved], [.. saved?.Saved ?? []], numbers, PaletteLibrary.MaxSets, Extension, Write);

        // The selection is written when it moves among the saved palettes, also from the picture palette to the one after it
        // (whose position among the saved ones can equal the earlier one's).
        if (library.PictureSelected || (saved is not null && !saved.PictureSelected && SavedSelected(saved) == SavedSelected(library)))
        {
            return;
        }

        NumberedFiles.WriteSelected(folder, numbers[SavedSelected(library)]);
    }

    /// <summary>Reads a palette file: one <c>#rrggbb</c> color a line; blank lines are skipped.</summary>
    /// <exception cref="InvalidDataException">A line is not a color, or there are no colors or too many.</exception>
    public static Palette Read(string path)
    {
        var colors = new List<uint>();
        foreach (var line in File.ReadLines(path, Encoding.UTF8))
        {
            var text = line.Trim();
            if (text.Length == 0)
            {
                continue;
            }

            if (!ColorMath.TryParseHex(text, out var color))
            {
                throw new InvalidDataException($"'{Path.GetFileName(path)}' has a line that is not a #rrggbb color: '{text}'.");
            }

            colors.Add(color);
            if (colors.Count > Session.MaxColors)
            {
                throw new InvalidDataException($"'{Path.GetFileName(path)}' has more than {Session.MaxColors} colors.");
            }
        }

        return colors.Count == 0 ? throw new InvalidDataException($"'{Path.GetFileName(path)}' has no colors.") : new Palette(colors);
    }

    private static void Write(Palette palette, string path)
    {
        var text = new StringBuilder();
        foreach (var color in palette.Colors)
        {
            text.Append(ColorMath.ToHex(color)).Append('\n');
        }

        SafeFile.WriteText(path, text.ToString());
    }

    // The position of the selected palette among the saved ones (the picture palette left out).
    private static int SavedSelected(PaletteLibrary library) =>
        library.Picture is { } picture && library.Selected > picture ? library.Selected - 1 : library.Selected;
}
