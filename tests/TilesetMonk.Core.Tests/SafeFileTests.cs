using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace TilesetMonk.Tests;

public sealed class SafeFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("tmonk-safe-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Write_NewFile_WritesContentAndLeavesNoTemporaryFile()
    {
        var path = Path.Combine(_folder, "a.txt");

        SafeFile.Write(path, stream => stream.Write("hello"u8));

        Assert.Equal("hello", File.ReadAllText(path));
        Assert.Equal([path], Directory.GetFiles(_folder));
    }

    [Fact]
    public void Write_ExistingFile_ReplacesIt()
    {
        var path = Path.Combine(_folder, "a.txt");
        SafeFile.Write(path, stream => stream.Write("old content"u8));

        SafeFile.Write(path, stream => stream.Write("new"u8));

        Assert.Equal("new", File.ReadAllText(path));
    }

    [Fact]
    public void Write_FailureWhileWriting_LeavesOldFileAndNoTemporaryFile()
    {
        var path = Path.Combine(_folder, "a.txt");
        SafeFile.Write(path, stream => stream.Write("keep me"u8));

        Assert.Throws<IOException>(() => SafeFile.Write(path, stream =>
        {
            stream.Write("half"u8);
            throw new IOException("disk full");
        }));

        Assert.Equal("keep me", File.ReadAllText(path));
        Assert.Equal([path], Directory.GetFiles(_folder));
    }

    [Fact]
    public void Source_WritesFilesOnlyThroughSafeFile()
    {
        // Ways of writing that empty a file before the new content is there (see AGENTS.md, Files).
        var unsafeWrite = new Regex(
            @"File\.(Create|WriteAll\w*|OpenWrite|AppendAll\w*)\s*\(|FileMode\.(Create|Truncate|OpenOrCreate)\b|new\s+StreamWriter\s*\(\s*(@?""|\w*[Pp]ath\b)",
            RegexOptions.CultureInvariant);
        var found = new StringBuilder();
        foreach (var file in Directory.GetFiles(Path.Combine(RepositoryRoot(), "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(file) == "SafeFile.cs" || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (unsafeWrite.IsMatch(lines[i]))
                {
                    found.AppendLine(CultureInfo.InvariantCulture, $"{Path.GetFileName(file)}:{i + 1}: {lines[i].Trim()}");
                }
            }
        }

        Assert.True(found.Length == 0, $"Write files with SafeFile.Write instead:{Environment.NewLine}{found}");
    }

    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "TilesetMonk.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException("TilesetMonk.slnx was not found above the test assembly.");
    }
}
