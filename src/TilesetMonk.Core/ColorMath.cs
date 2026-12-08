using System.Globalization;

namespace TilesetMonk;

/// <summary>Color helpers. Colors are 0xRRGGBB.</summary>
public static class ColorMath
{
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

    private static int Channel(double value) => (int)Math.Clamp(Math.Round(value), 0, 255);
}
