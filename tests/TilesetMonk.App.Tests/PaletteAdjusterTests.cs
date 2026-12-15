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

        Assert.Equal(0, adjuster.Saturation);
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
    public void Totals_AfterOtherKindAndEndOfRow_StayAndApplyTogether()
    {
        var session = new Session();
        var original = session.Document.Palette;
        var adjuster = new PaletteAdjuster();

        adjuster.Step(session, -1);
        adjuster.Step(session, -1);
        adjuster.EndRow();
        adjuster.Choose(AdjustKind.Hue);
        adjuster.Step(session, 1);
        adjuster.Refresh(session);

        Assert.Equal(-10, adjuster.Saturation);
        Assert.Equal(4, adjuster.Hue);
        Assert.Equal(original.Map(c => ColorMath.Adjust(c, 0, -10, 4)).Colors, session.Document.Palette.Colors);
    }

    [Fact]
    public void Reset_AfterChanges_GivesOriginalBackAsOneUndoStep()
    {
        var session = new Session();
        var original = session.Colors;
        var adjuster = new PaletteAdjuster();
        adjuster.Step(session, -1);
        adjuster.Choose(AdjustKind.Lightness);
        adjuster.Step(session, 1);
        var adjusted = session.Document.Palette.Colors.ToArray();

        var reset = adjuster.Reset(session);
        var afterReset = session.Colors;
        session.Undo();
        adjuster.Refresh(session);

        Assert.True(reset);
        Assert.Same(original, afterReset);
        Assert.Equal(adjusted, session.Document.Palette.Colors);
        Assert.Equal(-5, adjuster.Saturation);
        Assert.Equal(2, adjuster.Lightness);
    }

    [Fact]
    public void Reset_NothingAdjusted_DoesNothing()
    {
        var session = new Session();

        Assert.False(new PaletteAdjuster().Reset(session));
        Assert.False(session.Undo());
    }

    [Fact]
    public void Refresh_AfterUndo_GivesEarlierTotalsBack()
    {
        var session = new Session();
        var adjuster = new PaletteAdjuster();
        adjuster.Add(session, AdjustKind.Saturation, -20);
        adjuster.Add(session, AdjustKind.Hue, 10);

        session.Undo();
        adjuster.Refresh(session);

        Assert.Equal(-20, adjuster.Saturation);
        Assert.Equal(0, adjuster.Hue);
    }

    [Fact]
    public void Refresh_PaletteChangedOtherwise_MakesItTheNewOriginal()
    {
        var session = new Session();
        var adjuster = new PaletteAdjuster();
        adjuster.Add(session, AdjustKind.Saturation, -20);

        session.SetColor(2, 0x123456);
        adjuster.Refresh(session);

        Assert.False(adjuster.IsAdjusted);
        Assert.False(adjuster.Reset(session));
        Assert.Equal(0x123456u, session.Document.Palette[2]);
    }

    [Fact]
    public void Add_Twice_IsTwoUndoSteps()
    {
        var session = new Session();
        var adjuster = new PaletteAdjuster();

        adjuster.Add(session, AdjustKind.Saturation, -20);
        adjuster.Add(session, AdjustKind.Saturation, -20);
        session.Undo();
        adjuster.Refresh(session);

        Assert.Equal(-20, adjuster.Saturation);
    }

    [Theory]
    [InlineData(AdjustKind.Saturation, -1, "-5%")]
    [InlineData(AdjustKind.Hue, 1, "+4 deg")]
    [InlineData(AdjustKind.Lightness, 1, "+2 pt")]
    [InlineData(AdjustKind.Brightness, 1, "+5%")]
    [InlineData(AdjustKind.Contrast, -1, "-5%")]
    public void Describe_AfterOneStep_ShowsTotal(AdjustKind kind, int direction, string expected)
    {
        var adjuster = new PaletteAdjuster();
        adjuster.Choose(kind);

        adjuster.Step(new Session(), direction);

        Assert.Equal(expected, adjuster.Describe(kind));
    }

    [Fact]
    public void Summary_AllTotals_ShowsThemInShort()
    {
        var session = new Session();
        var adjuster = new PaletteAdjuster();
        adjuster.Add(session, AdjustKind.Saturation, -15);
        adjuster.Add(session, AdjustKind.Hue, 8);

        Assert.Equal("S-15 H+8", adjuster.Summary());
    }

    [Fact]
    public void Step_BrightnessAndContrastThenReset_GivesOriginalBackExactly()
    {
        var session = new Session();
        var before = session.Colors.Colors.ToArray();
        var adjuster = new PaletteAdjuster();

        adjuster.Choose(AdjustKind.Brightness);
        adjuster.Step(session, 1);
        adjuster.Choose(AdjustKind.Contrast);
        adjuster.Step(session, 1);
        var adjusted = session.Colors.Colors.ToArray();
        adjuster.Reset(session);

        Assert.NotEqual(before, adjusted);
        Assert.Equal(before, session.Colors.Colors);
        Assert.Equal("none", adjuster.Summary());
    }

    [Fact]
    public void Summary_BrightnessAndContrast_ShowsThemToo()
    {
        var session = new Session();
        var adjuster = new PaletteAdjuster();
        adjuster.Add(session, AdjustKind.Brightness, 5);
        adjuster.Add(session, AdjustKind.Contrast, -10);

        Assert.Equal("B+5 C-10", adjuster.Summary());
    }
}
