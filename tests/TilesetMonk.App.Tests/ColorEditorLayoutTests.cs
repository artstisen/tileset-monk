using AsciiCanvas;

namespace TilesetMonk.App.Tests;

public sealed class ColorEditorLayoutTests
{
    private static readonly ColorEditorLayout _place = ColorEditorLayout.For(new CellRect(0, 1, 120, 44), 30);

    [Fact]
    public void GridAt_EveryCellOfEverySwatch_FindsItsSteps()
    {
        for (var light = -ColorEditor.Reach; light <= ColorEditor.Reach; light++)
        {
            for (var hue = -ColorEditor.Reach; hue <= ColorEditor.Reach; hue++)
            {
                var swatch = _place.GridSwatch(hue, light);

                Assert.Equal((hue, light), _place.GridAt(swatch.X, swatch.Y));
                Assert.Equal((hue, light), _place.GridAt(swatch.Right - 1, swatch.Bottom - 1));
            }
        }
    }

    [Fact]
    public void SaturationAt_Swatches_FindTheirSteps()
    {
        for (var saturation = -ColorEditor.Reach; saturation <= ColorEditor.Reach; saturation++)
        {
            var swatch = _place.SaturationSwatch(saturation);

            Assert.Equal(saturation, _place.SaturationAt(swatch.X + 1, swatch.Y + 1));
        }
    }

    [Fact]
    public void GridAt_OutsideGrid_IsNothing()
    {
        Assert.Null(_place.GridAt(_place.Left - 1, _place.GridTop));
        Assert.Null(_place.GridAt(_place.Left, _place.GridTop - 1));
        Assert.Null(_place.SaturationAt(_place.Left, _place.GridTop));
    }

    [Fact]
    public void Box_HoldsEverything()
    {
        Assert.True(_place.Box.Contains(_place.Old.X, _place.Old.Y));
        Assert.True(_place.Box.Contains(_place.SaturationSwatch(ColorEditor.Reach).Right - 1, _place.HintsTop + 1));
    }

    [Fact]
    public void Slots_AreDistinctAndFitTheColorCount()
    {
        var slots = new List<int> { 0, 1 };
        for (var light = -ColorEditor.Reach; light <= ColorEditor.Reach; light++)
        {
            for (var hue = -ColorEditor.Reach; hue <= ColorEditor.Reach; hue++)
            {
                slots.Add(ColorEditorLayout.GridSlot(hue, light));
            }
        }

        for (var saturation = -ColorEditor.Reach; saturation <= ColorEditor.Reach; saturation++)
        {
            slots.Add(ColorEditorLayout.SaturationSlot(saturation));
        }

        Assert.Equal(ColorEditor.ColorCount, slots.Distinct().Count());
        Assert.All(slots, s => Assert.InRange(s, 0, ColorEditor.ColorCount - 1));
    }

    [Fact]
    public void PaletteAt_EachSwatch_FindsItsColor()
    {
        for (var color = 0; color < _place.PaletteCount; color++)
        {
            var (column, row) = _place.PaletteSwatch(color);

            Assert.Equal(color, _place.PaletteAt(column, row));
            Assert.Equal(color, _place.PaletteAt(column + 1, row));
        }
    }

    [Fact]
    public void PaletteAt_AfterLastColorOrOutside_IsNothing()
    {
        // 30 colors: the third row holds 6, so the seventh place there is empty.
        Assert.Equal(3, _place.PaletteRows);
        Assert.Null(_place.PaletteAt(_place.Left + 12, _place.PaletteTop + 2));
        Assert.Null(_place.PaletteAt(_place.Left, _place.PaletteTop - 1));
        Assert.Null(_place.PaletteAt(_place.Left + (ScreenLayout.SwatchesPerRow * 2), _place.PaletteTop));
    }

    [Fact]
    public void Palette_SitsBetweenOldAndNewAndGrid()
    {
        Assert.True(_place.PaletteTop > _place.New.Bottom);
        Assert.True(_place.GridTop > _place.PaletteTop + _place.PaletteRows);
    }

    [Fact]
    public void Hex_RightOfNewInsideBox()
    {
        Assert.True(_place.Hex.X > _place.New.Right);
        Assert.InRange(_place.Hex.Y, _place.New.Y, _place.New.Bottom - 1);
        Assert.True(_place.Box.Contains(_place.Hex.Right - 1, _place.Hex.Y));
        Assert.True(_place.Hex.Right < _place.Box.Right);
    }

    [Fact]
    public void Done_RightOfTitle_IsInTheBoxClearOfTheOtherParts()
    {
        var done = _place.Done;

        Assert.Equal(_place.Top, done.Y);
        Assert.Equal(_place.GridSwatch(ColorEditor.Reach, 0).Right, done.Right);
        Assert.True(_place.Box.Contains(done.Right - 1, done.Y));
        Assert.True(done.X > _place.Left + "Outline color".Length);
    }
}
