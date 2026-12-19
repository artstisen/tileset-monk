using System.Runtime.Versioning;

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

    // The test is skipped on Windows; the attribute tells the analyzer the Unix calls below run elsewhere only.
    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void Write_UnixFileMode_KeepsIt()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Unix file modes exist on Linux and macOS only.");
        }

        var path = Path.Combine(_folder, "private.txt");
        File.WriteAllText(path, "old");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        SafeFile.Write(path, stream => stream.Write("new"u8));

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
    }

    [Fact]
    public void Write_SymbolicLink_WritesTheFileItPointsTo()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Making symbolic links on Windows needs extra rights.");
        }

        var real = Path.Combine(_folder, "real.txt");
        var link = Path.Combine(_folder, "link.txt");
        File.WriteAllText(real, "old");
        File.CreateSymbolicLink(link, real);

        SafeFile.Write(link, stream => stream.Write("new"u8));

        Assert.Equal("new", File.ReadAllText(real));
        Assert.NotNull(new FileInfo(link).LinkTarget);
    }

    [Fact]
    public void WriteText_Text_IsUtf8WithoutAMark()
    {
        var path = Path.Combine(Path.GetTempPath(), $"tmonk-{Guid.NewGuid():N}.txt");
        try
        {
            SafeFile.WriteText(path, "\u00e6\n");

            Assert.Equal([0xC3, 0xA6, 0x0A], File.ReadAllBytes(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
