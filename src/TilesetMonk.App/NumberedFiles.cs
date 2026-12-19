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

    // The sets in order, and the index of the selected one (0 when that is not known). When a file is missing (removed by hand, or
    // by a program that syncs the folder), those after it are kept and get the numbers without the gap.
    public static (List<T> Sets, int Selected) ReadAll<T>(string folder, int max, string extension, Func<string, T> read)
    {
        List<int> numbers = [.. Enumerable.Range(1, max).Where(number => File.Exists(FileFor(folder, number, extension)))];
        List<T> sets = [.. numbers.Select(number => read(FileFor(folder, number, extension)))];
        var selected = Math.Max(0, numbers.IndexOf(ReadSelected(folder)));
        if (numbers.Count > 0 && numbers[^1] != numbers.Count)
        {
            for (var i = 0; i < numbers.Count; i++)
            {
                if (numbers[i] != i + 1)
                {
                    File.Move(FileFor(folder, numbers[i], extension), FileFor(folder, i + 1, extension));
                }
            }

            WriteSelected(folder, selected + 1);
        }

        return (sets, selected);
    }

    // The number of the selected set (1 for the first), or 1 when selected.txt is missing or not a number.
    private static int ReadSelected(string folder)
    {
        var path = Path.Combine(folder, SelectedFile);
        return File.Exists(path)
            && int.TryParse(File.ReadAllText(path, Encoding.UTF8).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? number
                : 1;
    }

    public static void WriteSelected(string folder, int number)
    {
        SafeFile.WriteText(Path.Combine(folder, SelectedFile), string.Create(CultureInfo.InvariantCulture, $"{number}\n"));
    }

    // The numbers of the files of a library just read: no gaps.
    public static List<int> NumbersOf(int count) => [.. Enumerable.Range(1, count)];

    // Writes the sets that changed and deletes the files of those that are gone. numbers are the files this program read or wrote, in
    // the order of the sets, and follows what happens here, also when a write fails: another window can have added files, which are
    // never replaced or deleted, so a new set gets a number after them. saved is what the files hold; empty when that is not known.
    // With more sets than before, the last is written first: a set that moved to a later file is then safe there before the file it
    // was in is replaced.
    public static void SaveAll<T>(
        string folder, IReadOnlyList<T> sets, IReadOnlyList<T> saved, List<int> numbers, int max, string extension, Action<T, string> write)
        where T : class
    {
        while (numbers.Count < sets.Count)
        {
            var number = numbers.Count == 0 ? 1 : numbers[^1] + 1;
            while (File.Exists(FileFor(folder, number, extension)))
            {
                number++;
            }

            numbers.Add(number <= max ? number : throw new IOException($"The folder has the most files it can hold ({max})."));
        }

        for (var step = 0; step < sets.Count; step++)
        {
            var i = sets.Count > saved.Count ? sets.Count - 1 - step : step;
            if (i >= saved.Count || !ReferenceEquals(saved[i], sets[i]))
            {
                write(sets[i], FileFor(folder, numbers[i], extension));
            }
        }

        while (numbers.Count > sets.Count)
        {
            File.Delete(FileFor(folder, numbers[^1], extension));
            numbers.RemoveAt(numbers.Count - 1);
        }
    }
}
