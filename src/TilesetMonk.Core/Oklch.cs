namespace TilesetMonk;

/// <summary>
/// A color in OKLCH, a perceptual color space: equal steps in each value look about equally big, whatever the color. Changing
/// the hue keeps the lightness, which is not so in HSL. Used to adjust palettes and to show variations of a color.
/// </summary>
/// <param name="L">Lightness, 0 (black) to 1 (white).</param>
/// <param name="C">Chroma (saturation), 0 for gray; colors on a screen reach about 0.37.</param>
/// <param name="H">Hue in degrees, 0 to 360 (about 30 is red, 110 yellow, 140 green, 265 blue); meaningless when C is 0.</param>
public readonly record struct Oklch(double L, double C, double H);
