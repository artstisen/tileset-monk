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
}
