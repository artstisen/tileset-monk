using System.Globalization;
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

    private const string SelectedFile = "selected.txt";

    /// <summary>The saved palettes in <paramref name="folder"/>, or null when the folder holds none.</summary>
    /// <exception cref="InvalidDataException">A palette file is not valid.</exception>
    public static PaletteLibrary? Load(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        var sets = Enumerable.Range(1, PaletteLibrary.MaxSets)
            .Select(position => FileFor(folder, position))
            .TakeWhile(File.Exists)
            .Select(Read)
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
        return new PaletteLibrary(sets, selected);
    }

    /// <summary>
    /// Saves the saved palettes of <paramref name="library"/> (<see cref="PaletteLibrary.Saved"/>) to <paramref name="folder"/>: the
    /// palettes that are not the same objects as in <paramref name="saved"/> (all of them when it is null), the selected number
    /// when a saved palette is selected, and no files for palettes that are gone.
    /// </summary>
    public static void Save(string folder, PaletteLibrary library, PaletteLibrary? saved)
    {
        ArgumentNullException.ThrowIfNull(library);
        Directory.CreateDirectory(folder);
        var now = library.Saved.ToList();
        var before = saved?.Saved.ToList();
        for (var i = 0; i < now.Count; i++)
        {
            if (before is null || i >= before.Count || !ReferenceEquals(before[i], now[i]))
            {
                Write(now[i], FileFor(folder, i + 1));
            }
        }

        // Files after the last palette belong to palettes that were deleted (the numbers stay in order without gaps).
        for (var number = now.Count + 1; number <= PaletteLibrary.MaxSets && File.Exists(FileFor(folder, number)); number++)
        {
            File.Delete(FileFor(folder, number));
        }

        // The selection is written when it moves among the saved palettes, also from the picture palette to the one after it
        // (whose position among the saved ones can equal the earlier one's).
        if (library.PictureSelected || (saved is not null && !saved.PictureSelected && SavedSelected(saved) == SavedSelected(library)))
        {
            return;
        }

        var text = Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{SavedSelected(library) + 1}\n"));
        SafeFile.Write(Path.Combine(folder, SelectedFile), stream => stream.Write(text));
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

        var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text.ToString());
        SafeFile.Write(path, stream => stream.Write(bytes));
    }

    // The position of the selected palette among the saved ones (the picture palette left out).
    private static int SavedSelected(PaletteLibrary library) =>
        library.Picture is { } picture && library.Selected > picture ? library.Selected - 1 : library.Selected;

    private static string FileFor(string folder, int number) =>
        Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{number:00}.colors"));
}
