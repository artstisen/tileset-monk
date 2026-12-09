namespace TilesetMonk.App.Tests;

public sealed class DataFolderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("tmonk-data-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Resolve_WritableProgramFolder_UsesDataFolderBesideProgram()
    {
        var program = Directory.CreateDirectory(Path.Combine(_root, "program")).FullName;

        var data = DataFolder.Resolve(program, Path.Combine(_root, "fallback"));

        Assert.Equal(Path.Combine(program, "data"), data);
        Assert.True(Directory.Exists(data));
        Assert.Empty(Directory.GetFiles(data));
        Assert.False(Directory.Exists(Path.Combine(_root, "fallback")));
    }

    [Fact]
    public void Resolve_ProgramFolderCannotHoldData_UsesFallback()
    {
        // A file where the program folder would be: no data folder can be made inside it.
        var program = Path.Combine(_root, "program-file");
        File.WriteAllText(program, "not a folder");
        var fallback = Path.Combine(_root, "user", "data");

        var data = DataFolder.Resolve(program, fallback);

        Assert.Equal(fallback, data);
        Assert.True(Directory.Exists(fallback));
    }
}
