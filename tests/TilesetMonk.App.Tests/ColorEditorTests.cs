namespace TilesetMonk.App.Tests;

public sealed class ColorEditorTests
{
    [Fact]
    public void Step_ThenReset_GoesBackToOriginal()
    {
        var editor = new ColorEditor(ColorEditorTarget.PaletteColor, 0x554A2F, 3);

        editor.Step(1, 2, 0);
        var moved = editor.Current;
        editor.Reset();

        Assert.NotEqual(0x554A2Fu, moved);
        Assert.Equal(0x554A2Fu, editor.Current);
    }

    [Fact]
    public void Step_Twice_WalksFromNewCenter()
    {
        var editor = new ColorEditor(ColorEditorTarget.PaletteColor, 0x554A2F);

        editor.Step(0, 1, 0);
        var once = editor.Current;
        editor.Step(0, 1, 0);

        Assert.Equal(ColorMath.Vary(once, 0, 1, 0), editor.Current);
    }

    [Fact]
    public void Colors_InSlotOrder_MatchVariations()
    {
        var editor = new ColorEditor(ColorEditorTarget.PaletteColor, 0x266636);

        var colors = editor.Colors();

        Assert.Equal(ColorEditor.ColorCount, colors.Length);
        Assert.Equal(0x266636u, colors[0]);
        Assert.Equal(0x266636u, colors[ColorEditorLayout.GridSlot(0, 0)]);
        Assert.Equal(editor.Variation(-3, 3, 0), colors[ColorEditorLayout.GridSlot(-3, 3)]);
        Assert.Equal(editor.Variation(2, -1, 0), colors[ColorEditorLayout.GridSlot(2, -1)]);
        Assert.Equal(editor.Variation(0, 0, 3), colors[ColorEditorLayout.SaturationSlot(3)]);
    }

    [Fact]
    public void Pick_PaletteColor_BecomesCenterOfVariations()
    {
        var editor = new ColorEditor(ColorEditorTarget.Outline, 0x101010);

        editor.Pick(0x266636);

        Assert.Equal(0x266636u, editor.Current);
        Assert.Equal(0x101010u, editor.Original);
        Assert.Equal(0x266636u, editor.Colors()[ColorEditorLayout.GridSlot(0, 0)]);
    }
}
