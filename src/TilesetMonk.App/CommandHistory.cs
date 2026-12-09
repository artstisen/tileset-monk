using System.Text;

namespace TilesetMonk.App;

/// <summary>
/// The commands typed lately, kept in a text file in the data folder so Up recalls them after a restart: one command a line,
/// oldest first and newest last. Only the last <see cref="MaxCommands"/> are kept; a new command goes at the end and the oldest
/// leaves from the top.
/// </summary>
public static class CommandHistory
{
    /// <summary>The most commands kept in the file.</summary>
    public const int MaxCommands = 25;

    /// <summary>The file the commands are saved to, in the data folder.</summary>
    public const string FileName = "history.txt";

    // A line longer than this is not a command anyone typed; it is left out, so a damaged file cannot fill the command line.
    private const int MaxLineLength = 4096;

    /// <summary>The commands in <paramref name="path"/>, oldest first; none when there is no file.</summary>
    public static IReadOnlyList<string> Read(string path)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        var lines = File.ReadLines(path, Encoding.UTF8)
            .Select(line => line.Trim())
            .Where(line => line.Length is > 0 and <= MaxLineLength);
        return [.. lines.TakeLast(MaxCommands)];
    }

    /// <summary>Saves the last <see cref="MaxCommands"/> of <paramref name="commands"/> (oldest first) to <paramref name="path"/>.</summary>
    public static void Write(string path, IEnumerable<string> commands)
    {
        var text = new StringBuilder();
        foreach (var command in commands.TakeLast(MaxCommands))
        {
            text.Append(command).Append('\n');
        }

        var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text.ToString());
        SafeFile.Write(path, stream => stream.Write(bytes));
    }
}
