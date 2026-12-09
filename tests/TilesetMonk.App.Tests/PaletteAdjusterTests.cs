namespace TilesetMonk.App.Tests;

public sealed class PaletteAdjusterTests
{
    [Fact]
    public void Step_DownThenBackUp_GivesColorsBackExactly()
    {
        var session = new Session();
        var before = session.Document.Palette.Colors.ToArray();
        var adjuster = new PaletteAdjuster();

        adjuster.Step(session, -1);
        adjuster.Step(session, -1);
        adjuster.Step(session, 1);
        adjuster.Step(session, 1);

        Assert.Equal(0, adjuster.Total);
        Assert.Equal(before, session.Document.Palette.Colors);
    }

    [Fact]
    public void Step_RowOfClicks_IsOneUndoStep()
    {
        var session = new Session();
        var before = session.Document.Palette.Colors.ToArray();
        var adjuster = new PaletteAdjuster();

        adjuster.Step(session, -1);
        adjuster.Step(session, -1);
        adjuster.Step(session, -1);
        session.Undo();

        Assert.Equal(before, session.Document.Palette.Colors);
        Assert.False(session.Undo());
    }

    [Fact]
    public void End_ThenStep_StartsNewUndoStep()
    {
        var session = new Session();
        var adjuster = new PaletteAdjuster();
        adjuster.Step(session, -1);
        var afterFirstRow = session.Document.Palette.Colors.ToArray();

        adjuster.End();
        adjuster.Step(session, -1);
        session.Undo();

        Assert.Equal(afterFirstRow, session.Document.Palette.Colors);
    }

    [Theory]
    [InlineData(AdjustKind.Saturation, -1, "-5%")]
    [InlineData(AdjustKind.Hue, 1, "+4 deg")]
    [InlineData(AdjustKind.Lightness, 1, "+2 pt")]
    public void Describe_AfterOneStep_ShowsTotal(AdjustKind kind, int direction, string expected)
    {
        var adjuster = new PaletteAdjuster();
        adjuster.Choose(kind);

        adjuster.Step(new Session(), direction);

        Assert.Equal(expected, adjuster.Describe());
    }

    [Fact]
    public void Choose_OtherKind_EndsRow()
    {
        var adjuster = new PaletteAdjuster();
        adjuster.Step(new Session(), 1);

        adjuster.Choose(AdjustKind.Hue);

        Assert.Equal(0, adjuster.Total);
    }
}
