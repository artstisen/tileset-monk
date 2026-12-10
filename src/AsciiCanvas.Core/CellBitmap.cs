namespace AsciiCanvas;

/// <summary>
/// A small one-bit picture that fills one cell, for custom glyphs (<see cref="CellCanvas.SetGlyph"/>). Set pixels are painted in the
/// cell's foreground color, clear pixels show its background. The pixels are stretched to the cell, so a 3x5 bitmap in a cell
/// of 9x15 device pixels gets 3x3-pixel squares. Instances are immutable.
/// </summary>
public sealed class CellBitmap
{
    /// <summary>The largest width and height a bitmap can have.</summary>
    public const int MaxSize = 32;

    private readonly bool[] _pixels;

    /// <summary>Creates a bitmap from pixels in rows, top to bottom, each row left to right.</summary>
    /// <param name="width">The width in pixels (1 to <see cref="MaxSize"/>).</param>
    /// <param name="height">The height in pixels (1 to <see cref="MaxSize"/>).</param>
    /// <param name="pixels">Exactly <paramref name="width"/> x <paramref name="height"/> values; true is set.</param>
    public CellBitmap(int width, int height, ReadOnlySpan<bool> pixels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, MaxSize);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, MaxSize);
        if (pixels.Length != width * height)
        {
            throw new ArgumentException($"Expected {width * height} pixels for {width}x{height}, got {pixels.Length}.", nameof(pixels));
        }

        Width = width;
        Height = height;
        _pixels = pixels.ToArray();
    }

    /// <summary>The width in pixels.</summary>
    public int Width { get; }

    /// <summary>The height in pixels.</summary>
    public int Height { get; }

    /// <summary>Gets whether a pixel is set.</summary>
    /// <param name="x">The column of the pixel, from the left.</param>
    /// <param name="y">The row of the pixel, from the top.</param>
    public bool this[int x, int y]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(x);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
            ArgumentOutOfRangeException.ThrowIfNegative(y);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);
            return _pixels[(y * Width) + x];
        }
    }

    /// <summary>
    /// Creates a bitmap from text rows of equal length: <c>#</c> is a set pixel, <c>.</c> or a space a clear one.
    /// </summary>
    /// <example><code>var tile = CellBitmap.Parse("#.#", ".#.", "#.#", ".#.", "#.#");</code></example>
    /// <param name="rows">The rows, top to bottom.</param>
    /// <returns>The bitmap.</returns>
    public static CellBitmap Parse(params ReadOnlySpan<string> rows)
    {
        if (rows.Length == 0)
        {
            throw new ArgumentException("At least one row is required.", nameof(rows));
        }

        var width = rows[0].Length;
        var pixels = new bool[width * rows.Length];
        for (var y = 0; y < rows.Length; y++)
        {
            var row = rows[y] ?? throw new ArgumentException("Rows cannot be null.", nameof(rows));
            if (row.Length != width)
            {
                throw new ArgumentException($"Row {y} has {row.Length} characters; row 0 has {width}.", nameof(rows));
            }

            for (var x = 0; x < width; x++)
            {
                pixels[(y * width) + x] = row[x] switch
                {
                    '#' => true,
                    '.' or ' ' => false,
                    var c => throw new ArgumentException($"Unexpected character '{c}' in row {y}; use '#' for set and '.' for clear.", nameof(rows)),
                };
            }
        }

        return new CellBitmap(width, rows.Length, pixels);
    }
}
