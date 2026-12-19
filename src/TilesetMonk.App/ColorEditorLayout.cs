using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>
/// Where the color editor's parts are: a box at the top-left of the view, over the picture, with the old and new color, the
/// palette shown (laid out as in the panel), a grid of variations (hue across, lightness down) and a row of saturation steps.
/// Pure math, so drawing and clicks agree.
/// </summary>
public readonly record struct ColorEditorLayout(int Left, int Top, int PaletteCount)
{
    private const int SwatchWidth = 4;
    private const int SwatchHeight = 2;
    private const int Side = (2 * ColorEditor.Reach) + 1;

    /// <summary>The box, frame included.</summary>
    public CellRect Box => new(Left - 2, Top - 1, (Side * SwatchWidth) + 4, HintsTop - Top + 4);

    public CellRect Old => new(Left, Top + 3, 10, 3);

    public CellRect New => new(Left + 12, Top + 3, 10, 3);

    /// <summary>The Hex button (" Hex ") to the right of New, in its middle row: a color code typed on the command line.</summary>
    public CellRect Hex => new(Left + 24, Top + 4, 5, 1);

    /// <summary>The Done button (" Done ") at the right of the title row: uses the color chosen, as Enter and New do.</summary>
    public CellRect Done => new(Left + (Side * SwatchWidth) - 6, Top, 6, 1);

    /// <summary>The first row of palette swatches (2 cells wide, <see cref="ScreenLayout.SwatchesPerRow"/> a row), under a label.</summary>
    public int PaletteTop => Top + 8;

    public int PaletteRows => (PaletteCount + ScreenLayout.SwatchesPerRow - 1) / ScreenLayout.SwatchesPerRow;

    public int GridTop => PaletteTop + PaletteRows + 2;

    public int SaturationTop => GridTop + (Side * SwatchHeight) + 2;

    public int HintsTop => SaturationTop + SwatchHeight + 1;

    public static ColorEditorLayout For(CellRect view, int paletteCount) => new(view.X + 3, view.Y + 1, paletteCount);

    /// <summary>The first of a palette swatch's two cells.</summary>
    public (int Column, int Row) PaletteSwatch(int color) =>
        (Left + ((color % ScreenLayout.SwatchesPerRow) * 2), PaletteTop + (color / ScreenLayout.SwatchesPerRow));

    /// <summary>The palette color whose swatch is at a cell, or null.</summary>
    public int? PaletteAt(int column, int row)
    {
        var x = column - Left;
        var y = row - PaletteTop;
        if (x < 0 || y < 0 || x >= ScreenLayout.SwatchesPerRow * 2 || y >= PaletteRows)
        {
            return null;
        }

        var color = (y * ScreenLayout.SwatchesPerRow) + (x / 2);
        return color < PaletteCount ? color : null;
    }

    /// <summary>The cells of a grid swatch: hue steps across (-3 left), lightness steps down (3 at the top).</summary>
    public CellRect GridSwatch(int hueSteps, int lightnessSteps) =>
        new(Left + ((hueSteps + ColorEditor.Reach) * SwatchWidth), GridTop + ((ColorEditor.Reach - lightnessSteps) * SwatchHeight), SwatchWidth, SwatchHeight);

    public CellRect SaturationSwatch(int saturationSteps) =>
        new(Left + ((saturationSteps + ColorEditor.Reach) * SwatchWidth), SaturationTop, SwatchWidth, SwatchHeight);

    /// <summary>The hue and lightness steps of the grid swatch at a cell, or null.</summary>
    public (int Hue, int Lightness)? GridAt(int column, int row)
    {
        var x = column - Left;
        var y = row - GridTop;
        if (x < 0 || y < 0 || x >= Side * SwatchWidth || y >= Side * SwatchHeight)
        {
            return null;
        }

        return ((x / SwatchWidth) - ColorEditor.Reach, ColorEditor.Reach - (y / SwatchHeight));
    }

    /// <summary>The saturation steps of the swatch at a cell, or null.</summary>
    public int? SaturationAt(int column, int row)
    {
        var x = column - Left;
        return row >= SaturationTop && row < SaturationTop + SwatchHeight && x is >= 0 and < Side * SwatchWidth
            ? (x / SwatchWidth) - ColorEditor.Reach
            : null;
    }

    /// <summary>
    /// The canvas slot of each editor color, after the colors of the palette shown: 0 original, 1 current, then the grid and the saturation
    /// row (see <see cref="ColorEditor.Colors"/>).
    /// </summary>
    public static int GridSlot(int hueSteps, int lightnessSteps) =>
        2 + ((ColorEditor.Reach - lightnessSteps) * Side) + hueSteps + ColorEditor.Reach;

    public static int SaturationSlot(int saturationSteps) => 2 + (Side * Side) + saturationSteps + ColorEditor.Reach;
}
