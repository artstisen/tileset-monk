using System.Globalization;
using System.Text;

namespace TilesetMonk.App;

// The files of a library in a folder of the data folder (TilesetStore, PaletteStore): one file a set, numbered in order without
// gaps (01.tiles, 02.tiles, ...), and the number of the selected set in selected.txt.
internal static class NumberedFiles
{
    private const string SelectedFile = "selected.txt";

    public static string FileFor(string folder, int number, string extension) =>
        Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{number:00}{extension}"));

    // The sets from 01 on, up to the first number with no file.
    public static List<T> ReadAll<T>(string folder, int max, string extension, Func<string, T> read) =>
        [.. Enumerable.Range(1, max).Select(number => FileFor(folder, number, extension)).TakeWhile(File.Exists).Select(read)];

    // The index of the selected set (0 for the first), or 0 when selected.txt is missing or not a number.
    public static int ReadSelected(string folder)
    {
        var path = Path.Combine(folder, SelectedFile);
        return File.Exists(path)
            && int.TryParse(File.ReadAllText(path, Encoding.UTF8).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? number - 1
                : 0;
    }

    public static void WriteSelected(string folder, int selected)
    {
        var text = Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{selected + 1}\n"));
        SafeFile.Write(Path.Combine(folder, SelectedFile), stream => stream.Write(text));
    }

    // The files after the last set belong to sets that were deleted.
    public static void DeleteAfter(string folder, int count, int max, string extension)
    {
        for (var number = count + 1; number <= max && File.Exists(FileFor(folder, number, extension)); number++)
        {
            File.Delete(FileFor(folder, number, extension));
        }
    }
}
