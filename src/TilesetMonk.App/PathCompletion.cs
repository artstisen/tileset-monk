namespace TilesetMonk.App;

/// <summary>
/// Completes the file or folder name at the end of a command line that takes one (<c>open</c>, <c>save</c>, <c>export</c>,
/// <c>colors from</c>, <c>tiles</c>, <c>savetiles</c>, <c>stamp</c>, <c>out</c>), as a terminal does with Tab: as far as all matches agree, with a
/// separator after a folder. <c>~</c> is the home folder, <c>/</c> and <c>\</c> both separate folders, and names match without
/// regard to case on Windows and with it elsewhere, as the file system does.
/// </summary>
public static class PathCompletion
{
    /// <summary>
    /// The completion of <paramref name="line"/>, or null when the line does not end in a file name a command takes (or the folder
    /// cannot be read).
    /// </summary>
    public static Completion? Complete(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (PathStart(line) is not { } start)
        {
            return null;
        }

        var typed = line[start..];
        var lastSeparator = typed.LastIndexOfAny(['/', '\\']);
        var typedFolder = typed[..(lastSeparator + 1)];
        var prefix = typed[(lastSeparator + 1)..];
        var separator = lastSeparator >= 0 ? typed[lastSeparator] : Path.DirectorySeparatorChar;
        string folder;
        List<string> names;
        try
        {
            folder = typedFolder.Length == 0 ? Directory.GetCurrentDirectory() : ParsedCommand.ExpandPath(typedFolder);
            if (!Directory.Exists(folder))
            {
                return null;
            }

            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            names = [.. new DirectoryInfo(folder).EnumerateFileSystemInfos()
                .Where(entry => entry.Name.StartsWith(prefix, comparison))
                .Select(entry => entry is DirectoryInfo ? entry.Name + separator : entry.Name)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ThenBy(name => name, StringComparer.Ordinal)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }

        var head = line[..start] + typedFolder;
        return new Completion(head + CommonStart(names, prefix), [.. names.Select(name => head + name)], names);
    }

    // Where the file name starts in a line of a command that takes one: after the command (and "from"), and for export only while
    // no setting follows. Null for other lines.
    private static int? PathStart(string line)
    {
        var parsed = ParsedCommand.Parse(line);
        var words = parsed.Name switch
        {
            "open" or "save" or "tiles" or "savetiles" or "stamp" or "out" => 1,
            "export" when parsed.FirstSetting(0) == parsed.Count => 1,
            "colors" when parsed.Count >= 1 && parsed.Arguments[0].Equals("from", StringComparison.OrdinalIgnoreCase) => 2,
            _ => 0,
        };
        if (words == 0 || line.Contains('"', StringComparison.Ordinal))
        {
            return null;
        }

        // Skip the command words and the spaces after them; a line that ends right after them completes in the current folder.
        var index = 0;
        for (var word = 0; word < words; word++)
        {
            while (index < line.Length && char.IsWhiteSpace(line[index]))
            {
                index++;
            }

            while (index < line.Length && !char.IsWhiteSpace(line[index]))
            {
                index++;
            }
        }

        if (index >= line.Length)
        {
            return null;
        }

        while (index < line.Length && char.IsWhiteSpace(line[index]))
        {
            index++;
        }

        return index;
    }

    // As far as all names agree, keeping the case of the first; at least what was typed.
    private static string CommonStart(List<string> names, string typed)
    {
        if (names.Count == 0)
        {
            return typed;
        }

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var common = names[0];
        foreach (var name in names.Skip(1))
        {
            var length = 0;
            while (length < common.Length && length < name.Length
                && string.Compare(common, length, name, length, 1, comparison) == 0)
            {
                length++;
            }

            common = common[..length];
        }

        return common.Length >= typed.Length ? common : typed;
    }
}
