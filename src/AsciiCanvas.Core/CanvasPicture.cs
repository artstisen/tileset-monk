namespace AsciiCanvas;

/// <summary>
/// An image the host shows under the cells (<see cref="PictureLayer"/>): opaque pixels as 0xRRGGBB, row by row. Immutable, so a
/// frame can hold it while the program makes the next one; the host keeps its copy for the screen until a new picture comes.
/// </summary>
public sealed class CanvasPicture
{
    /// <summary>The largest width or height, in pixels.</summary>
    public const int MaxSize = 16384;

    private readonly uint[] _pixels;

    /// <summary>Makes a picture from a copy of <paramref name="pixels"/>.</summary>
    /// <param name="width">The width in pixels, 1 to <see cref="MaxSize"/>.</param>
    /// <param name="height">The height in pixels, 1 to <see cref="MaxSize"/>.</param>
    /// <param name="pixels">The pixels as 0xRRGGBB, row by row (the top byte is ignored).</param>
    public CanvasPicture(int width, int height, ReadOnlySpan<uint> pixels)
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

    /// <summary>The pixels as 0xRRGGBB, row by row.</summary>
    public ReadOnlySpan<uint> Pixels => _pixels;
}
