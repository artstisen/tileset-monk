namespace TilesetMonk;

/// <summary>An opaque picture in memory: pixels as 0xRRGGBB, row by row from the top-left.</summary>
public sealed class RgbImage
{
    private readonly uint[] _pixels;

    /// <summary>Creates a picture filled with <paramref name="fill"/>.</summary>
    /// <param name="width">The width in pixels (at least 1).</param>
    /// <param name="height">The height in pixels (at least 1).</param>
    /// <param name="fill">The color of every pixel, as 0xRRGGBB.</param>
    public RgbImage(int width, int height, uint fill = 0)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        Width = width;
        Height = height;
        _pixels = new uint[checked(width * height)];
        _pixels.AsSpan().Fill(fill & 0xFFFFFF);
    }

    // Takes the array as it is, without a copy: for samples made inside the library.
    internal RgbImage(int width, int height, uint[] pixels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfNotEqual(pixels.Length, width * height, nameof(pixels));
        Width = width;
        Height = height;
        _pixels = pixels;
    }

    /// <summary>The width in pixels.</summary>
    public int Width { get; }

    /// <summary>The height in pixels.</summary>
    public int Height { get; }

    /// <summary>True when the file was cut off, so a part of the picture is missing (black).</summary>
    public bool IsIncomplete { get; internal init; }

    /// <summary>The pixels as 0xRRGGBB, row by row.</summary>
    public ReadOnlySpan<uint> Pixels => _pixels;

    /// <summary>The pixels, writable, for the code in this library that fills a whole picture at once.</summary>
    internal Span<uint> WritablePixels => _pixels;

    /// <summary>Gets or sets a pixel as 0xRRGGBB.</summary>
    /// <param name="x">The column, from the left.</param>
    /// <param name="y">The row, from the top.</param>
    public uint this[int x, int y]
    {
        get => _pixels[Index(x, y)];
        set => _pixels[Index(x, y)] = value & 0xFFFFFF;
    }

    private int Index(int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(y, Height);
        return (y * Width) + x;
    }
}
