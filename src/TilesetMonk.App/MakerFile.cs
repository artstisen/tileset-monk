using System.Text;

namespace TilesetMonk.App;

/// <summary>
/// The author and the copyright line written into exported files, kept in a text file in the data folder, so they are typed once:
/// <c>author: ...</c> and <c>copyright: ...</c>, a line each.
/// </summary>
public static class MakerFile
{
    /// <summary>The name of the file in the data folder.</summary>
    public const string FileName = "maker.txt";

    private const string AuthorLabel = "author:";
    private const string CopyrightLabel = "copyright:";

    /// <summary>The texts in <paramref name="path"/>; null for one that is not there or could not be written into a file.</summary>
    public static (string? Author, string? Copyright) Read(string path)
    {
        if (!File.Exists(path))
        {
            return (null, null);
        }

        var lines = File.ReadLines(path, Encoding.UTF8).Take(100).ToList();
        return (Find(AuthorLabel), Find(CopyrightLabel));

        string? Find(string label) => lines
            .Where(line => line.StartsWith(label, StringComparison.OrdinalIgnoreCase))
            .Select(line => line[label.Length..].Trim())
            .FirstOrDefault(ExportMetadata.IsValid);
    }

    /// <summary>Saves the texts to <paramref name="path"/>.</summary>
    public static void Write(string path, string? author, string? copyright)
    {
        var text = (author is null ? string.Empty : $"{AuthorLabel} {author}\n") + (copyright is null ? string.Empty : $"{CopyrightLabel} {copyright}\n");
        var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text);
        SafeFile.Write(path, stream => stream.Write(bytes));
    }
}
