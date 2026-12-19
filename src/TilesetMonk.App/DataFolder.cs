namespace TilesetMonk.App;

/// <summary>
/// Where Tileset Monk keeps files between runs (tilesets, palettes, the last commands and actions, and who makes the pictures): a <c>data</c> folder next to the
/// program, so the data goes with the program folder. Only when the program folder cannot be written to (a program installed for all users) is it
/// "TilesetMonk/data" in the user's application data. The folder is made at the first start.
/// </summary>
public static class DataFolder
{
    /// <summary>
    /// The one tileset file of a data folder from before there were several tilesets; it becomes the first tileset of the library
    /// (<see cref="TilesetStore"/>).
    /// </summary>
    public const string TilesetFile = "tileset.tiles";

    /// <summary>The data folder for this program.</summary>
    /// <remarks>
    /// On Linux, the folder for application data (~/.config) need not exist yet: without DoNotVerify the name comes back empty, and
    /// the data would go in the folder the program is started from.
    /// </remarks>
    public static string Resolve() => Resolve(
        AppContext.BaseDirectory,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "TilesetMonk", "data"));

    /// <summary>The <c>data</c> folder in <paramref name="programFolder"/> if it can be written to; otherwise <paramref name="fallback"/>.</summary>
    /// <exception cref="IOException">Neither folder can be made.</exception>
    public static string Resolve(string programFolder, string fallback)
    {
        var data = Path.Combine(programFolder, "data");
        if (IsWritable(data))
        {
            return data;
        }

        Directory.CreateDirectory(fallback);
        return fallback;
    }

    // Writing a small file that deletes itself is the only sure test: folder permissions alone do not tell (read-only media,
    // Program Files under UAC, a full disk).
    private static bool IsWritable(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var probe = Path.Combine(folder, $".write-test-{Guid.NewGuid():N}");
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
            {
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
