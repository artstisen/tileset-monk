using System.Globalization;

namespace TilesetMonk;

/// <summary>Color helpers. Colors are 0xRRGGBB.</summary>
public static class ColorMath
{
    /// <summary>The largest offset of <see cref="Shade"/>.</summary>
    public const double MaxShadeOffset = 10;

    /// <summary>The smallest offset of <see cref="Shade"/>, and the step between offsets.</summary>
    public const double MinShadeOffset = 0.1;

    /// <summary>The offset of <see cref="Shade"/> for a faint texture.</summary>
    public const double DefaultShadeOffset = 3;

    /// <summary>
    /// The difference between two colors: squared RGB distance weighted 2:4:3, a cheap approximation of how different
    /// colors look (green differences show most, blue least). 0 for equal colors.
    /// </summary>
    /// <param name="a">The first color.</param>
    /// <param name="b">The second color.</param>
    /// <returns>The weighted squared distance.</returns>
    public static int Distance(uint a, uint b) =>
        Distance((int)((a >> 16) & 0xFF), (int)((a >> 8) & 0xFF), (int)(a & 0xFF), b);

    /// <summary>Formats a color as <c>#rrggbb</c>.</summary>
    /// <param name="color">The color.</param>
    /// <returns>The text.</returns>
    public static string ToHex(uint color) => "#" + (color & 0xFFFFFF).ToString("x6", CultureInfo.InvariantCulture);

    /// <summary>Reads a color written as <c>#rrggbb</c> or <c>rrggbb</c>.</summary>
    /// <param name="text">The text.</param>
    /// <param name="color">The color, if the text is one.</param>
    /// <returns>True if the text is a color.</returns>
    public static bool TryParseHex(ReadOnlySpan<char> text, out uint color)
    {
        if (text.StartsWith("#"))
        {
            text = text[1..];
        }

        if (text.Length == 6 && uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out color))
        {
            return true;
        }

        color = 0;
        return false;
    }

    /// <summary>The color in OKLCH (perceptual lightness, chroma and hue).</summary>
    /// <param name="color">The color as 0xRRGGBB.</param>
    /// <returns>The same color in OKLCH.</returns>
    public static Oklch ToOklch(uint color)
    {
        var r = ToLinear((color >> 16) & 0xFF);
        var g = ToLinear((color >> 8) & 0xFF);
        var b = ToLinear(color & 0xFF);
        var l = Math.Cbrt((0.4122214708 * r) + (0.5363325363 * g) + (0.0514459929 * b));
        var m = Math.Cbrt((0.2119034982 * r) + (0.6806995451 * g) + (0.1073969566 * b));
        var s = Math.Cbrt((0.0883024619 * r) + (0.2817188376 * g) + (0.6299787005 * b));
        var lightness = (0.2104542553 * l) + (0.7936177850 * m) - (0.0040720468 * s);
        var a = (1.9779984951 * l) - (2.4285922050 * m) + (0.4505937099 * s);
        var bb = (0.0259040371 * l) + (0.7827717662 * m) - (0.8086757660 * s);
        var hue = Math.Atan2(bb, a) * 180 / Math.PI;
        return new Oklch(lightness, Math.Sqrt((a * a) + (bb * bb)), hue < 0 ? hue + 360 : hue);
    }

    /// <summary>
    /// The color for an OKLCH value. A value outside what a screen can show keeps its lightness and hue and loses chroma until it
    /// fits, so a too saturated color becomes the most saturated one there is, not a different hue.
    /// </summary>
    /// <param name="color">The color in OKLCH; lightness is kept within 0 to 1 and chroma at 0 or more.</param>
    /// <returns>The color as 0xRRGGBB.</returns>
    public static uint FromOklch(Oklch color)
    {
        var lightness = Math.Clamp(color.L, 0, 1);
        var chroma = Math.Max(0, color.C);
        if (!TryLinear(lightness, chroma, color.H, out var rgb))
        {
            double low = 0, high = chroma;
            for (var i = 0; i < 24; i++)
            {
                var middle = (low + high) / 2;
                if (TryLinear(lightness, middle, color.H, out _))
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            TryLinear(lightness, low, color.H, out rgb);
        }

        return (uint)((ToSrgb(rgb.R) << 16) | (ToSrgb(rgb.G) << 8) | ToSrgb(rgb.B));
    }

    /// <summary>
    /// Changes a color in OKLCH: <paramref name="lightness"/> is added to the lightness (0 to 1, so 0.05 is a small step),
    /// <paramref name="saturation"/> changes the chroma by a percentage (-100 makes gray, 20 is a fifth more), and
    /// <paramref name="hue"/> turns the hue by degrees. Grays stay gray when only the saturation changes.
    /// </summary>
    /// <param name="color">The color as 0xRRGGBB.</param>
    /// <param name="lightness">The change of lightness.</param>
    /// <param name="saturation">The change of chroma, in percent.</param>
    /// <param name="hue">The change of hue, in degrees.</param>
    /// <returns>The changed color.</returns>
    public static uint Adjust(uint color, double lightness = 0, double saturation = 0, double hue = 0)
    {
        var c = ToOklch(color);
        return FromOklch(new Oklch(c.L + lightness, c.C * Math.Max(0, 1 + (saturation / 100)), c.H + hue));
    }

    /// <summary>
    /// Changes the OKLCH lightness of a color, keeping chroma and hue: <paramref name="brightness"/> (a percentage) raises the
    /// lightness to a power, 2 to the power of -brightness/100, so 100 lightens the middle tones as a square root does and -100
    /// darkens them as a square does, while black and white stay; <paramref name="contrast"/> (a percentage) moves the lightness
    /// away from <paramref name="middle"/> (100 doubles the distance, -100 draws every color to it), after the brightness.
    /// </summary>
    /// <param name="color">The color as 0xRRGGBB.</param>
    /// <param name="brightness">The change of brightness, in percent.</param>
    /// <param name="contrast">The change of contrast, in percent.</param>
    /// <param name="middle">The lightness (0 to 1) the contrast spreads from.</param>
    /// <returns>The changed color.</returns>
    public static uint AdjustTone(uint color, double brightness, double contrast, double middle)
    {
        if (brightness == 0 && contrast == 0)
        {
            return color & 0xFFFFFF;
        }

        var c = ToOklch(color);
        var lightness = Math.Pow(Math.Clamp(c.L, 0, 1), Math.Pow(2, -brightness / 100));
        lightness = middle + ((lightness - middle) * Math.Max(0, 1 + (contrast / 100)));
        return FromOklch(c with { L = lightness });
    }

    /// <summary>
    /// A color a little lighter than <paramref name="color"/>, or a little darker when a lighter one would be nearly white, with
    /// the same hue: for a texture on an area of the color. Near black the step is larger, because a small one could not be seen.
    /// </summary>
    /// <param name="color">The color as 0xRRGGBB.</param>
    /// <param name="offset">How far from the color, <see cref="MinShadeOffset"/> (the next color there is) to <see cref="MaxShadeOffset"/> (clearly visible).</param>
    /// <returns>The shade, never the color itself.</returns>
    public static uint Shade(uint color, double offset = DefaultShadeOffset)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(offset, MinShadeOffset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, MaxShadeOffset);
        const double nearlyWhite = 0.945;
        var step = offset * 0.015;
        var darkestVisible = offset < 1 ? 0.07 + (offset * 0.1) : 0.16 + (offset * 0.01);
        var c = ToOklch(color);
        var lightness = c.L + step > nearlyWhite ? c.L - step : Math.Max(c.L + step, darkestVisible);

        // A small step can round to the color itself: go on to the next color there is.
        var further = lightness < c.L ? -0.0005 : 0.0005;
        uint shade;
        while ((shade = FromOklch(c with { L = lightness })) == (color & 0xFFFFFF))
        {
            lightness += further;
        }

        return shade;
    }

    /// <summary>
    /// A variation of a color, a number of steps away in hue (8 degrees a step), lightness (0.035 a step) and saturation (about a
    /// sixth of the chroma a step, and at least a little, so a gray can get some color). 0, 0, 0 is the color itself.
    /// </summary>
    /// <param name="color">The color as 0xRRGGBB.</param>
    /// <param name="hueSteps">Steps of hue; positive turns toward the next hue on the color wheel.</param>
    /// <param name="lightnessSteps">Steps of lightness; positive is lighter.</param>
    /// <param name="saturationSteps">Steps of saturation; positive is more saturated.</param>
    /// <returns>The variation.</returns>
    public static uint Vary(uint color, int hueSteps, int lightnessSteps, int saturationSteps)
    {
        if (hueSteps == 0 && lightnessSteps == 0 && saturationSteps == 0)
        {
            return color & 0xFFFFFF;
        }

        var c = ToOklch(color);
        var chroma = Math.Max(0, c.C + (saturationSteps * Math.Max(0.012, c.C * 0.18)));
        return FromOklch(new Oklch(c.L + (lightnessSteps * 0.035), chroma, c.H + (hueSteps * 8)));
    }

    internal static int Distance(int r, int g, int b, uint other)
    {
        var dr = r - (int)((other >> 16) & 0xFF);
        var dg = g - (int)((other >> 8) & 0xFF);
        var db = b - (int)(other & 0xFF);
        return (2 * dr * dr) + (4 * dg * dg) + (3 * db * db);
    }

    internal static uint Pack(double r, double g, double b) =>
        (uint)((Channel(r) << 16) | (Channel(g) << 8) | Channel(b));

    internal static int Luminance(uint color) =>
        ((int)((color >> 16) & 0xFF) * 299) + ((int)((color >> 8) & 0xFF) * 587) + ((int)(color & 0xFF) * 114);

    private static double ToLinear(uint channel)
    {
        var c = channel / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    private static int ToSrgb(double linear)
    {
        var c = linear <= 0.0031308 ? 12.92 * linear : (1.055 * Math.Pow(linear, 1 / 2.4)) - 0.055;
        return Channel(c * 255);
    }

    // OKLCH to linear sRGB; false when the color lies outside sRGB (a channel below 0 or above 1, with a little slack for rounding).
    private static bool TryLinear(double lightness, double chroma, double hue, out (double R, double G, double B) rgb)
    {
        var radians = hue * Math.PI / 180;
        var a = chroma * Math.Cos(radians);
        var b = chroma * Math.Sin(radians);
        var l = Math.Pow(lightness + (0.3963377774 * a) + (0.2158037573 * b), 3);
        var m = Math.Pow(lightness - (0.1055613458 * a) - (0.0638541728 * b), 3);
        var s = Math.Pow(lightness - (0.0894841775 * a) - (1.2914855480 * b), 3);
        rgb = (
            (4.0767416621 * l) - (3.3077115913 * m) + (0.2309699292 * s),
            (-1.2684380046 * l) + (2.6097574011 * m) - (0.3413193965 * s),
            (-0.0041960863 * l) - (0.7034186147 * m) + (1.7076147010 * s));
        const double slack = 1e-4;
        return rgb.R is >= -slack and <= 1 + slack && rgb.G is >= -slack and <= 1 + slack && rgb.B is >= -slack and <= 1 + slack;
    }

    private static int Channel(double value) => (int)Math.Clamp(Math.Round(value), 0, 255);
}
