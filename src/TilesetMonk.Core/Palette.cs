namespace TilesetMonk;

/// <summary>
/// The colors a document can use, up to 256, so a cell stores color indexes (as an AsciiCanvas cell does) and a color can be
/// changed for every cell that uses it at once. Immutable.
/// </summary>
public sealed class Palette
{
    /// <summary>The most colors a palette can hold.</summary>
    public const int MaxColors = 256;

    private readonly uint[] _colors;

    /// <summary>Creates a palette.</summary>
    /// <param name="colors">1 to <see cref="MaxColors"/> colors as 0xRRGGBB.</param>
    public Palette(IEnumerable<uint> colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        _colors = [.. colors.Select(c => c & 0xFFFFFF)];
        if (_colors.Length is 0 or > MaxColors)
        {
            throw new ArgumentException($"A palette holds 1 to {MaxColors} colors; got {_colors.Length}.", nameof(colors));
        }
    }

    /// <summary>The colors as 0xRRGGBB; a cell refers to a color by its index here.</summary>
    public IReadOnlyList<uint> Colors => _colors;

    /// <summary>The index of the first color equal to <paramref name="color"/> (0xRRGGBB), or -1.</summary>
    public int IndexOf(uint color) => Array.IndexOf(_colors, color & 0xFFFFFF);

    /// <summary>The number of colors.</summary>
    public int Count => _colors.Length;

    /// <summary>Gets a color by index.</summary>
    /// <param name="index">The index, 0 to <see cref="Count"/> - 1.</param>
    public uint this[int index] => _colors[index];

    /// <summary>Finds the color that looks closest to <paramref name="color"/> (by <see cref="ColorMath.Distance(uint, uint)"/>).</summary>
    /// <param name="color">The color to match, as 0xRRGGBB.</param>
    /// <returns>The index of the closest color; the lowest index wins a tie.</returns>
    public byte Nearest(uint color) =>
        Nearest((int)((color >> 16) & 0xFF), (int)((color >> 8) & 0xFF), (int)(color & 0xFF));

    /// <summary>Returns a palette with one color changed; cells using that index show the new color.</summary>
    /// <param name="index">The index to change.</param>
    /// <param name="color">The new color as 0xRRGGBB.</param>
    /// <returns>The new palette.</returns>
    public Palette With(int index, uint color)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        var colors = (uint[])_colors.Clone();
        colors[index] = color;
        return new Palette(colors);
    }

    /// <summary>Returns a palette with every color changed by <paramref name="change"/>, in the same order (cells keep their colors' places).</summary>
    /// <param name="change">Gives the new color for each color, as 0xRRGGBB.</param>
    /// <returns>The new palette.</returns>
    public Palette Map(Func<uint, uint> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return new Palette(_colors.Select(change));
    }

    /// <summary>
    /// A foreground for a tile whose two colors would be the same, so its shape can be seen: the first color after
    /// <paramref name="background"/> that looks different, or else the nearest one before it that does. A palette whose colors
    /// all look the same gives <paramref name="background"/> back.
    /// </summary>
    /// <param name="background">The index of the background color.</param>
    /// <returns>The index of the foreground color to use.</returns>
    public byte Contrasting(byte background)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(background, Count);
        var color = _colors[background];
        for (var i = background + 1; i < _colors.Length; i++)
        {
            if (_colors[i] != color)
            {
                return (byte)i;
            }
        }

        for (var i = background - 1; i >= 0; i--)
        {
            if (_colors[i] != color)
            {
                return (byte)i;
            }
        }

        return background;
    }

    internal byte Nearest(int r, int g, int b)
    {
        var best = 0;
        var bestDistance = int.MaxValue;
        for (var i = 0; i < _colors.Length; i++)
        {
            var distance = ColorMath.Distance(r, g, b, _colors[i]);
            if (distance < bestDistance)
            {
                best = i;
                bestDistance = distance;
            }
        }

        return (byte)best;
    }
}
