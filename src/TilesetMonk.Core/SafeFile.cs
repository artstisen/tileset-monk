using System.Text;

namespace TilesetMonk;

/// <summary>
/// Writes files so they are never left empty or half written: the content goes to a temporary file next to the target, is flushed
/// to the disk, and then takes the place of the target in one step. If anything fails, the old file is left as it was.
/// </summary>
public static class SafeFile
{
    /// <summary>Writes a file through <paramref name="write"/>, replacing any file at <paramref name="path"/>.</summary>
    /// <param name="path">The file to write.</param>
    /// <param name="write">Writes the content to the stream it is given (it must not close the stream).</param>
    public static void Write(string path, Action<Stream> write)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(write);
        var target = RealPath(Path.GetFullPath(path));
        var folder = Path.GetDirectoryName(target) ?? throw new ArgumentException($"'{path}' is not a file path.", nameof(path));

        // The temporary file is in the same folder, so the move is a rename on the same volume and happens in one step.
        var temporary = Path.Combine(folder, $".{Path.GetFileName(target)}.{Guid.NewGuid():N}.tmp");
        var moved = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }

            KeepUnixMode(target, temporary);
            File.Move(temporary, target, overwrite: true);
            moved = true;
        }
        finally
        {
            if (!moved)
            {
                DeleteQuietly(temporary);
            }
        }
    }

    /// <summary>Writes a text file in UTF-8 (without a byte order mark), replacing any file at <paramref name="path"/>.</summary>
    /// <param name="path">The file to write.</param>
    /// <param name="text">The content, with the line ends it should have.</param>
    public static void WriteText(string path, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var bytes = Encoding.UTF8.GetBytes(text);
        Write(path, stream => stream.Write(bytes));
    }

    /// <summary>
    /// Deletes the temporary files that a program stopped in the middle of a write left in <paramref name="folder"/>. Only for a
    /// folder of the program itself. One that is being written now is in use and stays, or that write fails and can be tried again.
    /// </summary>
    /// <param name="folder">The folder; nothing happens when it does not exist.</param>
    public static void DeleteLeftovers(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in Directory.GetFiles(folder, ".*.tmp"))
        {
            // As Write names them: .<name>.<32 digits>.tmp.
            if (Guid.TryParseExact(Path.GetExtension(Path.GetFileNameWithoutExtension(file)).TrimStart('.'), "N", out _))
            {
                DeleteQuietly(file);
            }
        }
    }

    // A symbolic link is followed, so the file it points to is written and the link stays.
    private static string RealPath(string path)
    {
        var info = new FileInfo(path);
        return info.LinkTarget is not null && info.ResolveLinkTarget(returnFinalTarget: true) is { } real ? real.FullName : path;
    }

    // On Linux and macOS the new file gets the permissions of the file it replaces (a file kept private stays private).
    private static void KeepUnixMode(string target, string temporary)
    {
        if (!OperatingSystem.IsWindows() && File.Exists(target))
        {
            File.SetUnixFileMode(temporary, File.GetUnixFileMode(target));
        }
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A temporary file left behind is harmless, and a write that failed has a better message already.
        }
    }
}
