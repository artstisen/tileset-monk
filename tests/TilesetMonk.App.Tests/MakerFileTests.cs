namespace TilesetMonk.App.Tests;

public sealed class MakerFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("tmonk-maker-").FullName;

    private string MakerPath => Path.Combine(_folder, MakerFile.FileName);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Read_NoFile_GivesNothing() => Assert.Equal((null, null), MakerFile.Read(MakerPath));

    [Theory]
    [InlineData("A. Maker: tiles", "\u00A9 2026 A. Maker")]
    [InlineData(null, "free to use")]
    [InlineData(null, null)]
    public void Write_ThenRead_GivesTheTextsBack(string? author, string? copyright)
    {
        MakerFile.Write(MakerPath, author, copyright);

        Assert.Equal((author, copyright), MakerFile.Read(MakerPath));
    }

    [Fact]
    public void Read_TextThatCannotBeWritten_IsLeftOut()
    {
        File.WriteAllText(MakerPath, $"author: {new string('a', ExportMetadata.MaxLength + 1)}\ncopyright:\nother\n");

        Assert.Equal((null, null), MakerFile.Read(MakerPath));
    }
}
