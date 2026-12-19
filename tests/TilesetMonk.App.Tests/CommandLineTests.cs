namespace TilesetMonk.App.Tests;

public sealed class CommandLineTests
{
    [Fact]
    public void Backspace_Emoji_RemovesItWhole()
    {
        var line = new CommandLine();
        line.Insert("a\U0001F600b");
        line.MoveCaret(-1);

        line.Backspace();
        Assert.Equal(("ab", 1), (line.Text, line.Caret));

        line.Insert("\U0001F600");
        line.MoveCaret(-1);
        Assert.Equal(1, line.Caret);
        line.Delete();
        Assert.Equal("ab", line.Text);
    }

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

    [Fact]
    public void Restore_SavedLines_ComeBeforeNewOnesInHistory()
    {
        var line = new CommandLine();
        line.Insert("new");
        line.Submit();

        line.Restore(["old 1", "old 2"]);
        line.Previous();
        var newest = line.Text;
        line.Previous();
        var before = line.Text;

        Assert.Equal(["old 1", "old 2", "new"], line.History);
        Assert.Equal("new", newest);
        Assert.Equal("old 2", before);
    }

    [Fact]
    public void SetText_Text_PutsItWithTheCaretAtTheEnd()
    {
        var line = new CommandLine();
        line.Insert("zoom");

        line.SetText("open a.png");

        Assert.Equal("open a.png", line.Text);
        Assert.Equal(10, line.Caret);
    }
}
