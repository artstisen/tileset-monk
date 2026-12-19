namespace TilesetMonk;

/// <summary>
/// The pixels of one tile: a small one-bit picture. Set pixels take the cell's foreground color, clear pixels its background.
/// Instances are immutable and compare by value.
/// </summary>
public sealed class TileMask : IEquatable<TileMask>
{
    /// <summary>The largest width and height a mask can have.</summary>
    public const int MaxSize = 32;

    private readonly bool[] _pixels;

    /// <summary>Creates a mask from pixels in rows, top to bottom, each row left to right.</summary>
    /// <param name="width">The width in pixels (1 to <see cref="MaxSize"/>).</param>
    /// <param name="height">The height in pixels (1 to <see cref="MaxSize"/>).</param>
    /// <param name="pixels">Exactly <paramref name="width"/> x <paramref name="height"/> values; true is set.</param>
    public TileMask(int width, int height, ReadOnlySpan<bool> pixels)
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
        foreach (var pixel in _pixels)
        {
            SetCount += pixel ? 1 : 0;
        }
    }

    /// <summary>The width in pixels.</summary>
    public int Width { get; }

    /// <summary>The height in pixels.</summary>
    public int Height { get; }

    /// <summary>The number of set pixels.</summary>
    public int SetCount { get; }

    /// <summary>Gets whether a pixel is set.</summary>
    /// <param name="x">The column, from the left.</param>
    /// <param name="y">The row, from the top.</param>
    public bool this[int x, int y]
    {
        get
        {
            ThrowIfOutside(x, y);
            return _pixels[(y * Width) + x];
        }
    }

    /// <summary>Gets whether the pixel at a row-major index is set (index = y x <see cref="Width"/> + x).</summary>
    /// <param name="index">The index, 0 to <see cref="Width"/> x <see cref="Height"/> - 1.</param>
    /// <returns>True if the pixel is set.</returns>
    public bool IsSet(int index) => _pixels[index];

    /// <summary>True when the mask has both set and clear pixels, so a tile with it shows a shape in two colors.</summary>
    public bool HasShape => SetCount > 0 && SetCount < Width * Height;

    /// <summary>
    /// Creates a mask from text rows of equal length: <c>#</c> is a set pixel, <c>.</c> or a space a clear one.
    /// </summary>
    /// <param name="rows">The rows, top to bottom.</param>
    /// <returns>The mask.</returns>
    public static TileMask Parse(params ReadOnlySpan<string> rows)
    {
        if (rows.Length == 0)
        {
            throw new ArgumentException("At least one row is required.", nameof(rows));
        }

        var width = (rows[0] ?? throw new ArgumentException("Rows cannot be null.", nameof(rows))).Length;
        if (width is < 1 or > MaxSize || rows.Length > MaxSize)
        {
            throw new ArgumentException($"A tile is 1 to {MaxSize} pixels wide and high; this one is {width} x {rows.Length}.", nameof(rows));
        }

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

        return new TileMask(width, rows.Length, pixels);
    }

    /// <summary>Returns the mask as text rows (<c>#</c> set, <c>.</c> clear), the form <see cref="Parse"/> reads.</summary>
    /// <returns>One string per row, top to bottom.</returns>
    public IReadOnlyList<string> ToRows()
    {
        var rows = new string[Height];
        for (var y = 0; y < Height; y++)
        {
            rows[y] = string.Create(Width, (this, y), static (span, state) =>
            {
                for (var x = 0; x < span.Length; x++)
                {
                    span[x] = state.Item1[x, state.y] ? '#' : '.';
                }
            });
        }

        return rows;
    }

    /// <summary>Returns a copy with one pixel changed (the tile editor toggles pixels this way).</summary>
    /// <param name="x">The column, from the left.</param>
    /// <param name="y">The row, from the top.</param>
    /// <param name="value">True to set the pixel, false to clear it.</param>
    /// <returns>The changed mask, or this mask if the pixel already has that value.</returns>
    public TileMask With(int x, int y, bool value)
    {
        ThrowIfOutside(x, y);
        if (this[x, y] == value)
        {
            return this;
        }

        var pixels = (bool[])_pixels.Clone();
        pixels[(y * Width) + x] = value;
        return new TileMask(Width, Height, pixels);
    }

    /// <summary>Returns the mask mirrored left to right.</summary>
    /// <returns>The new mask.</returns>
    public TileMask FlipHorizontal() => Map((x, y) => this[Width - 1 - x, y]);

    /// <summary>Returns the mask mirrored top to bottom.</summary>
    /// <returns>The new mask.</returns>
    public TileMask FlipVertical() => Map((x, y) => this[x, Height - 1 - y]);

    /// <summary>Returns the mask with set and clear pixels swapped.</summary>
    /// <returns>The new mask.</returns>
    public TileMask Invert() => Map((x, y) => !this[x, y]);

    /// <summary>Returns a mask of the same size with no pixels set.</summary>
    /// <returns>The new mask.</returns>
    public TileMask Cleared() => Empty(Width, Height);

    /// <summary>Returns a mask with no pixels set.</summary>
    /// <param name="width">The width, 1 to <see cref="MaxSize"/>.</param>
    /// <param name="height">The height, 1 to <see cref="MaxSize"/>.</param>
    /// <returns>The new mask.</returns>
    public static TileMask Empty(int width, int height) => new(width, height, new bool[width * height]);

    /// <summary>
    /// The inside outline of the shape: strips of <paramref name="width"/> along every edge where a set pixel meets a clear pixel
    /// or the edge of the tile, plus a small square in each inner corner, so the line turns corners without a notch.
    /// </summary>
    /// <param name="width">The thickness of the line as a part of a pixel, more than 0 and at most 0.5.</param>
    /// <returns>The strips, in tile pixels; empty for a tile without set pixels.</returns>
    public IReadOnlyList<PixelRect> Outline(double width)
    {
        if (double.IsNaN(width) || width <= 0 || width > 0.5)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "The width must be more than 0 and at most 0.5.");
        }

        bool Clear(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height || !_pixels[(y * Width) + x];

        var strips = new List<PixelRect>();
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (Clear(x, y))
                {
                    continue;
                }

                if (Clear(x - 1, y))
                {
                    strips.Add(new PixelRect(x, y, width, 1));
                }

                if (Clear(x + 1, y))
                {
                    strips.Add(new PixelRect(x + 1 - width, y, width, 1));
                }

                if (Clear(x, y - 1))
                {
                    strips.Add(new PixelRect(x, y, 1, width));
                }

                if (Clear(x, y + 1))
                {
                    strips.Add(new PixelRect(x, y + 1 - width, 1, width));
                }

                // An inner corner: both neighbours toward the corner are set, the pixel across it is clear.
                foreach (var (dx, dy) in (ReadOnlySpan<(int, int)>)[(-1, -1), (1, -1), (-1, 1), (1, 1)])
                {
                    if (!Clear(x + dx, y) && !Clear(x, y + dy) && Clear(x + dx, y + dy))
                    {
                        strips.Add(new PixelRect(dx < 0 ? x : x + 1 - width, dy < 0 ? y : y + 1 - width, width, width));
                    }
                }
            }
        }

        return strips;
    }

    /// <inheritdoc/>
    public bool Equals(TileMask? other) =>
        other is not null && Width == other.Width && Height == other.Height && _pixels.AsSpan().SequenceEqual(other._pixels);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as TileMask);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Width);
        hash.Add(Height);
        foreach (var pixel in _pixels)
        {
            hash.Add(pixel);
        }

        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    public override string ToString() => string.Join('/', ToRows());

    private void ThrowIfOutside(int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);
    }

    private TileMask Map(Func<int, int, bool> pixel)
    {
        var pixels = new bool[Width * Height];
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                pixels[(y * Width) + x] = pixel(x, y);
            }
        }

        return new TileMask(Width, Height, pixels);
    }
}
