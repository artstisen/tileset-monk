namespace TilesetMonk.App.Tests;

public sealed class CommandHistoryTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("tmonk-history-").FullName;

    private string HistoryFile => Path.Combine(_root, CommandHistory.FileName);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Read_NoFile_ReturnsNone()
    {
        Assert.Empty(CommandHistory.Read(HistoryFile));
    }

    [Fact]
    public void Write_ThenRead_GivesCommandsBackOldestFirst()
    {
        CommandHistory.Write(HistoryFile, ["open my city.png", "grid 80", "export out.svg"]);

        Assert.Equal(["open my city.png", "grid 80", "export out.svg"], CommandHistory.Read(HistoryFile));
        Assert.Equal("open my city.png\ngrid 80\nexport out.svg\n", File.ReadAllText(HistoryFile));
    }

    [Fact]
    public void Write_MoreThanMax_KeepsNewestAtEndAndDropsOldest()
    {
        var commands = Enumerable.Range(1, CommandHistory.MaxCommands + 5).Select(i => $"zoom {i}").ToList();

        CommandHistory.Write(HistoryFile, commands);

        var saved = CommandHistory.Read(HistoryFile);
        Assert.Equal(CommandHistory.MaxCommands, saved.Count);
        Assert.Equal("zoom 6", saved[0]);
        Assert.Equal($"zoom {CommandHistory.MaxCommands + 5}", saved[^1]);
    }

    [Fact]
    public void Read_BlankAndOverlongLines_LeavesThemOut()
    {
        File.WriteAllText(HistoryFile, $"undo\n\n   \n{new string('x', 5000)}\r\nredo\r\n");

        Assert.Equal(["undo", "redo"], CommandHistory.Read(HistoryFile));
    }
}
