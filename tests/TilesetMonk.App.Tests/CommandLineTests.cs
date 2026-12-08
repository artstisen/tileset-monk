namespace TilesetMonk.App.Tests;

public sealed class CommandLineTests
{
    [Theory]
    [InlineData("grid 160 54", new[] { "grid", "160", "54" })]
    [InlineData("  open   \"C:\\my pictures\\city.png\" ", new[] { "open", "C:\\my pictures\\city.png" })]
    [InlineData("export out.png style=rounded", new[] { "export", "out.png", "style=rounded" })]
    [InlineData("", new string[0])]
    public void Split_Line_ReturnsWords(string line, string[] expected) => Assert.Equal(expected, CommandLine.Split(line));

    [Fact]
    public void Insert_AtCaret_InsertsAndMovesCaret()
    {
        var line = new CommandLine();
        line.Insert("gd");
        line.MoveCaret(-1);

        line.Insert("ri");

        Assert.Equal("grid", line.Text);
        Assert.Equal(3, line.Caret);
    }

    [Fact]
    public void Insert_TextWithLineBreak_TurnsItIntoSpace()
    {
        var line = new CommandLine();

        line.Insert("open a\nb");

        Assert.Equal("open a b", line.Text);
    }

    [Fact]
    public void Previous_AfterSubmits_WalksHistoryBackAndNextReturnsToEmpty()
    {
        var line = new CommandLine();
        line.Insert("first");
        line.Submit();
        line.Insert("second");
        line.Submit();

        line.Previous();
        var newest = line.Text;
        line.Previous();
        var oldest = line.Text;
        line.Next();
        line.Next();

        Assert.Equal("second", newest);
        Assert.Equal("first", oldest);
        Assert.Equal(string.Empty, line.Text);
    }
}
