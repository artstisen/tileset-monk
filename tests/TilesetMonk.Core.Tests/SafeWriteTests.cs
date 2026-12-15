using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace TilesetMonk.Tests;

/// <summary>Reads the source of src/ and fails on ways of writing that empty a file first (see AGENTS.md, Files).</summary>
public sealed partial class SafeWriteTests
{
    [Fact]
    public void SourceFiles_WriteFiles_OnlyThroughSafeFile()
    {
        var unsafeWrite = UnsafeWrite();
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

    // Ways of writing that empty a file before the new content is there (see AGENTS.md, Files).
    [GeneratedRegex(
        @"File\.(Create|WriteAll\w*|OpenWrite|AppendAll\w*)\s*\(|FileMode\.(Create|Truncate|OpenOrCreate)\b|new\s+StreamWriter\s*\(\s*(@?""|\w*[Pp]ath\b)",
        RegexOptions.CultureInvariant)]
    private static partial Regex UnsafeWrite();

    // Found from this source file rather than the test assembly, so the check works wherever the tests are built.
    private static string RepositoryRoot([CallerFilePath] string sourceFile = "")
    {
        for (var folder = new DirectoryInfo(Path.GetDirectoryName(sourceFile) ?? "."); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "TilesetMonk.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException("TilesetMonk.slnx was not found above the test source.");
    }
}
