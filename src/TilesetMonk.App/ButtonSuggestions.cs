namespace TilesetMonk.App;

/// <summary>
/// What a button of the button row writes on the command line, best first: the commands of its kind done or typed before (newest
/// first), then one made from the file open (its folder or name), then an example to edit. Nothing is run: the user decides.
/// </summary>
public static class ButtonSuggestions
{
    /// <summary>The suggestions for <paramref name="button"/>, best first; empty for <see cref="ActionButton.Help"/> and <see cref="ActionButton.Clear"/>, which write nothing.</summary>
    /// <param name="button">The button clicked.</param>
    /// <param name="earlier">Commands done or typed before, newest first.</param>
    /// <param name="projectPath">The project file open, if any.</param>
    /// <param name="sourceImage">The picture of the drawing, if any.</param>
    public static IReadOnlyList<string> For(ActionButton button, IEnumerable<string> earlier, string? projectPath, string? sourceImage)
    {
        ArgumentNullException.ThrowIfNull(earlier);
        if (button is ActionButton.Help or ActionButton.Clear)
        {
            return [];
        }

        List<string> suggestions = [.. earlier.Select(line => line.Trim()).Where(line => Matches(button, line)).Distinct(StringComparer.Ordinal)];
        foreach (var line in (ReadOnlySpan<string?>)[FromFile(button, projectPath, sourceImage), Example(button)])
        {
            if (line is not null && !suggestions.Contains(line, StringComparer.Ordinal))
            {
                suggestions.Add(line);
            }
        }

        return suggestions;
    }

    /// <summary>True when <paramref name="line"/> is a command the button writes, with a file name.</summary>
    public static bool Matches(ActionButton button, string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var parsed = ParsedCommand.Parse(line);
        return button switch
        {
            ActionButton.Open => parsed.Name == "open" && parsed.Count > 0,
            ActionButton.Save => parsed.Name == "save" && parsed.Count > 0,
            ActionButton.ExportPng => IsExport(parsed, ".png"),
            ActionButton.ExportSvg => IsExport(parsed, ".svg"),
            ActionButton.ColorsFrom => parsed.Name == "colors" && parsed.Count > 1
                && parsed.Arguments[0].Equals("from", StringComparison.OrdinalIgnoreCase),
            ActionButton.Stamp => parsed.Name == "stamp" && parsed.Count > 0,
            ActionButton.OutPng => parsed.Name == "out" && parsed.Text(0).Trim().EndsWith(".png", StringComparison.OrdinalIgnoreCase),
            ActionButton.OutSvg => parsed.Name == "out" && parsed.Text(0).Trim().EndsWith(".svg", StringComparison.OrdinalIgnoreCase),
            _ => false,
        };
    }

    private static bool IsExport(ParsedCommand parsed, string extension) =>
        parsed.Name == "export" && parsed.Text(0, parsed.FirstSetting(0)).Trim().EndsWith(extension, StringComparison.OrdinalIgnoreCase);

    // From the file open: its folder for open, colors from and stamp, and names next to it for save and export. Exports get "-tiles"
    // or "-out" in the name, so an export never takes the name of the picture it was made from.
    private static string? FromFile(ActionButton button, string? projectPath, string? sourceImage)
    {
        var file = projectPath ?? sourceImage;
        if (file is null)
        {
            return null;
        }

        var folder = Path.GetDirectoryName(file) ?? string.Empty;
        var name = Path.GetFileNameWithoutExtension(file);
        // A folder at the root of a drive (C:\ or /) already ends in a separator.
        var separator = Path.EndsInDirectorySeparator(folder) ? string.Empty : Path.DirectorySeparatorChar.ToString();
        return button switch
        {
            ActionButton.Open => $"open {folder}{separator}",
            ActionButton.Save => $"save {projectPath ?? Path.Combine(folder, name + ".tmonk")}",
            ActionButton.ExportPng => $"export {Quoted(Path.Combine(folder, name + "-tiles.png"))}",
            ActionButton.ExportSvg => $"export {Quoted(Path.Combine(folder, name + "-tiles.svg"))}",
            ActionButton.ColorsFrom => $"colors from {folder}{separator}",
            ActionButton.Stamp => $"stamp {folder}{separator}",
            ActionButton.OutPng => $"out {Path.Combine(folder, name + "-out.png")}",
            ActionButton.OutSvg => $"out {Path.Combine(folder, name + "-out.svg")}",
            _ => null,
        };
    }

    // Export reads a word with = in it as a setting, but not between quotes.
    private static string Quoted(string path) => path.Contains('=', StringComparison.Ordinal) ? $"\"{path}\"" : path;

    private static string? Example(ActionButton button) => button switch
    {
        ActionButton.Open => "open ~/Pictures/picture.png",
        ActionButton.Save => "save ~/Documents/my project.tmonk",
        ActionButton.ExportPng => "export ~/Pictures/my project.png scale=4",
        ActionButton.ExportSvg => "export ~/Pictures/my project.svg style=rounded",
        ActionButton.ColorsFrom => "colors from ~/Pictures/colors.png",
        ActionButton.Stamp => "stamp ~/Pictures/figure.png",
        ActionButton.OutPng => "out ~/Pictures/social.png",
        ActionButton.OutSvg => "out ~/Pictures/social.svg",
        _ => null,
    };
}
