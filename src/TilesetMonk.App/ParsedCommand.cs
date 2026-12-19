using System.Globalization;

namespace TilesetMonk.App;

/// <summary>
/// A command line split into the command name and its arguments, which keeps where each word was typed, so a file name can be
/// taken from the line as typed: spaces in it need no quotes (<c>open my picture.png</c>). Quotes still work, and are needed
/// only to end a file name before more arguments that are not settings.
/// </summary>
public sealed class ParsedCommand
{
    private readonly string _line;
    private readonly List<(string Text, int Start, int End, bool Quoted)> _words;

    private ParsedCommand(string line, List<(string Text, int Start, int End, bool Quoted)> words)
    {
        _line = line;
        _words = words;
    }

    /// <summary>The command name in lower case, or empty for an empty line.</summary>
    public string Name => _words.Count == 0 ? string.Empty : _words[0].Text.ToLowerInvariant();

    /// <summary>The number of arguments after the command name.</summary>
    public int Count => Math.Max(0, _words.Count - 1);

    /// <summary>The arguments after the command name, each without quotes.</summary>
    public IReadOnlyList<string> Arguments => [.. _words.Skip(1).Select(w => w.Text)];

    /// <summary>Splits a line into words at white space; double quotes keep white space inside a word. One that is not closed reaches to the end.</summary>
    public static ParsedCommand Parse(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var words = new List<(string, int, int, bool)>();
        var text = new System.Text.StringBuilder();
        var start = -1;
        var quoted = false;
        var hadQuote = false;
        for (var i = 0; i <= line.Length; i++)
        {
            var c = i < line.Length ? line[i] : ' ';
            if (i < line.Length && c == '"')
            {
                quoted = !quoted;
                hadQuote = true;
                start = start < 0 ? i : start;
            }
            else if (i == line.Length || (char.IsWhiteSpace(c) && !quoted))
            {
                if (start >= 0)
                {
                    words.Add((text.ToString(), start, i, hadQuote));
                    text.Clear();
                    start = -1;
                    hadQuote = false;
                }
            }
            else
            {
                text.Append(c);
                start = start < 0 ? i : start;
            }
        }

        return new ParsedCommand(line, words);
    }

    /// <summary>
    /// The arguments from <paramref name="from"/> up to (not including) <paramref name="to"/> as one text, the way they were
    /// typed: the white space between them is kept, and quotes are removed. A file name is read this way.
    /// </summary>
    /// <param name="from">The first argument (0 is the first after the command name).</param>
    /// <param name="to">The argument after the last one to take; null for all that follow.</param>
    public string Text(int from, int? to = null)
    {
        var end = Math.Min(to ?? Count, Count);
        if (from >= end)
        {
            return string.Empty;
        }

        if (end - from == 1)
        {
            return _words[from + 1].Text;
        }

        return _line[_words[from + 1].Start.._words[end].End].Replace("\"", string.Empty, StringComparison.Ordinal);
    }

    /// <summary>
    /// The arguments from <paramref name="from"/> on as typed, quotes too, for a text that is no file name. Quotes around all of it
    /// are removed.
    /// </summary>
    public string TextAsTyped(int from)
    {
        if (from >= Count)
        {
            return string.Empty;
        }

        var text = _line[_words[from + 1].Start..].Trim();
        return text.Length >= 2 && text[0] == '"' && text.IndexOf('"', 1) == text.Length - 1 ? text[1..^1].Trim() : text;
    }

    /// <summary>The index of the first argument from <paramref name="from"/> on that is a <c>name=value</c> setting (not quoted), or <see cref="Count"/>.</summary>
    public int FirstSetting(int from)
    {
        for (var i = from; i < Count; i++)
        {
            var word = _words[i + 1];
            if (!word.Quoted && word.Text.Contains('=', StringComparison.Ordinal))
            {
                return i;
            }
        }

        return Count;
    }

    /// <summary>
    /// A file or folder name as the user typed it, made full: <c>~</c> at the start means the home folder (as on Linux and macOS,
    /// and on Windows too), and a relative name is taken from the current folder.
    /// </summary>
    public static string ExpandPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var trimmed = path.Trim();
        if (trimmed == "~" || trimmed.StartsWith("~/", StringComparison.Ordinal) || trimmed.StartsWith("~\\", StringComparison.Ordinal))
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            trimmed = trimmed.Length <= 2 ? home : Path.Combine(home, trimmed[2..]);
        }

        return Path.GetFullPath(trimmed);
    }

    /// <summary>
    /// Reads a decimal number written with a point or a comma (<c>0.2</c> or <c>0,2</c>), whatever the language of the system. NaN
    /// and infinity are no numbers here: they pass any check of a range.
    /// </summary>
    public static bool TryParseDecimal(string text, out double value) =>
        double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

    /// <summary>Reads a corner of the export frame written as 12,30, in tile pixels.</summary>
    /// <exception cref="FormatException">The text is no corner.</exception>
    public static (int X, int Y) ParseCorner(string text)
    {
        var parts = text.Split(',');
        return parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var x)
            && int.TryParse(parts[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var y)
            && x is >= -ExportOptions.MaxCorner and <= ExportOptions.MaxCorner && y is >= -ExportOptions.MaxCorner and <= ExportOptions.MaxCorner
                ? (x, y)
                : throw new FormatException($"'{text}' is not a corner; use x,y in tile pixels, such as 12,30.");
    }

    /// <summary>Reads a size written as 1280x640.</summary>
    /// <exception cref="FormatException">The text is no size a picture can have.</exception>
    public static (int Width, int Height) ParseSize(string text)
    {
        var parts = text.Split('x', 'X');
        return parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var width)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var height)
            && width is >= 1 and <= PngExporter.MaxDimension && height is >= 1 and <= PngExporter.MaxDimension
                ? (width, height)
                : throw new FormatException($"'{text}' is not a size; use width x height in pixels, such as 1280x640 (at most {PngExporter.MaxDimension} each way).");
    }
}
