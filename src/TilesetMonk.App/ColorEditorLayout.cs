using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>
/// Where the color editor's parts are: a box at the top-left of the view, over the picture, with the old and new color, a grid of
/// variations (hue across, lightness down) and a row of saturation steps. Pure math, so drawing and clicks agree.
/// </summary>
public readonly record struct ColorEditorLayout(int Left, int Top)
{
    public const int SwatchWidth = 4;
    public const int SwatchHeight = 2;
    public const int Side = (2 * ColorEditor.Reach) + 1;

    /// <summary>The box, frame included.</summary>
    public CellRect Box => new(Left - 2, Top - 1, (Side * SwatchWidth) + 4, 31);

    public CellRect Old => new(Left, Top + 3, 10, 3);

    public CellRect New => new(Left + 12, Top + 3, 10, 3);

    public int GridTop => Top + 8;

    public int SaturationTop => GridTop + (Side * SwatchHeight) + 2;

    public int HintsTop => SaturationTop + SwatchHeight + 1;

    public static ColorEditorLayout For(CellRect view) => new(view.X + 3, view.Y + 1);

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
        return row >= SaturationTop && row < SaturationTop + SwatchHeight && x >= 0 && x < Side * SwatchWidth
            ? (x / SwatchWidth) - ColorEditor.Reach
            : null;
    }

    /// <summary>
    /// The canvas slot of each editor color, after the document's colors: 0 original, 1 current, then the grid and the saturation
    /// row (see <see cref="ColorEditor.Colors"/>).
    /// </summary>
    public static int GridSlot(int hueSteps, int lightnessSteps) =>
        2 + ((ColorEditor.Reach - lightnessSteps) * Side) + hueSteps + ColorEditor.Reach;

    public static int SaturationSlot(int saturationSteps) => 2 + (Side * Side) + saturationSteps + ColorEditor.Reach;
}
