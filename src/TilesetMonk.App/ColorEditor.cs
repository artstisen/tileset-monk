namespace TilesetMonk.App;

/// <summary>
/// The color being edited (Ctrl+click on a palette color, or the outline or canvas color button): the original, the color chosen
/// so far, and the variations around it. Choosing a variation makes it the new center, so the user walks step by step toward the color
/// wanted; choosing a palette color starts again from that color.
/// </summary>
public sealed class ColorEditor(ColorEditorTarget target, uint original, int index = 0)
{
    /// <summary>How many steps each way the grid and the saturation row show (3 makes 7 x 7 and 7).</summary>
    public const int Reach = 3;

    /// <summary>The number of extra canvas colors the editor shows: original, current, the grid and the saturation row.</summary>
    public const int ColorCount = 2 + ((2 * Reach) + 1) * ((2 * Reach) + 1) + ((2 * Reach) + 1);

    /// <summary>What the color is used for.</summary>
    public ColorEditorTarget Target { get; } = target;

    /// <summary>The palette index being edited, when <see cref="Target"/> is <see cref="ColorEditorTarget.PaletteColor"/>.</summary>
    public int Index { get; } = index;

    /// <summary>The color before editing.</summary>
    public uint Original { get; } = original & 0xFFFFFF;

    /// <summary>The color chosen so far; the center of the variations.</summary>
    public uint Current { get; private set; } = original & 0xFFFFFF;

    /// <summary>A variation of <see cref="Current"/>: steps of hue and lightness (the grid), or of saturation (the row).</summary>
    public uint Variation(int hueSteps, int lightnessSteps, int saturationSteps) =>
        ColorMath.Vary(Current, hueSteps, lightnessSteps, saturationSteps);

    /// <summary>Makes a variation the current color.</summary>
    public void Step(int hueSteps, int lightnessSteps, int saturationSteps) =>
        Current = Variation(hueSteps, lightnessSteps, saturationSteps);

    /// <summary>Makes another color (a palette color) the current one, to work from.</summary>
    public void Pick(uint color) => Current = color & 0xFFFFFF;

    /// <summary>Goes back to the original color.</summary>
    public void Reset() => Current = Original;

    /// <summary>
    /// The colors the editor shows, in the order of <see cref="ColorEditorLayout"/>'s slots: original, current, the grid row by
    /// row (lightest first, hue from left to right), then the saturation row (least first).
    /// </summary>
    public uint[] Colors()
    {
        var colors = new uint[ColorCount];
        colors[0] = Original;
        colors[1] = Current;
        var i = 2;
        for (var light = Reach; light >= -Reach; light--)
        {
            for (var hue = -Reach; hue <= Reach; hue++)
            {
                colors[i++] = Variation(hue, light, 0);
            }
        }

        for (var saturation = -Reach; saturation <= Reach; saturation++)
        {
            colors[i++] = Variation(0, 0, saturation);
        }

        return colors;
    }
}
