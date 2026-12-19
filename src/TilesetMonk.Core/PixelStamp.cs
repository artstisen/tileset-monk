namespace TilesetMonk;

/// <summary>
/// A small picture to put on a <see cref="PixelLayer"/>, pixel for pixel, with its transparent parts left out. Pixel art saved
/// enlarged (each pixel a block of 8 x 8, say) is brought back to one pixel for each.
/// </summary>
public sealed class PixelStamp
{
    // A picture is only brought back when both sides stay at least this long: a few large areas of one color are no enlarged pixels.
    private const int SmallestSide = 8;

    /// <summary>The most pixels a picture to stamp may have: it is put on a drawing pixel for pixel, so a photo is of no use.</summary>
    public const long MaxPixels = 16_000_000;

    private readonly uint?[] _pixels;

    /// <summary>Makes a stamp of pixels, row by row from the top-left.</summary>
    /// <param name="width">The width, at least 1.</param>
    /// <param name="height">The height, at least 1.</param>
    /// <param name="pixels">The colors as 0xRRGGBB, null for transparent: <paramref name="width"/> x <paramref name="height"/> of them.</param>
    public PixelStamp(int width, int height, ReadOnlySpan<uint?> pixels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        if (pixels.Length != (long)width * height)
        {
            throw new ArgumentException($"Expected {(long)width * height} pixels for {width}x{height}, got {pixels.Length}.", nameof(pixels));
        }

        Scale = ScaleOf(width, height, pixels);
        Width = width / Scale;
        Height = height / Scale;
        _pixels = new uint?[Width * Height];
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                _pixels[(y * Width) + x] = pixels[(y * Scale * width) + (x * Scale)];
            }
        }
    }

    /// <summary>The width in pixels.</summary>
    public int Width { get; }

    /// <summary>The height in pixels.</summary>
    public int Height { get; }

    /// <summary>How many times the picture was enlarged: 1 for a picture used as it is.</summary>
    public int Scale { get; }

    /// <summary>The color of a pixel, or null when it is transparent.</summary>
    public uint? this[int x, int y]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(x);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(x, Width);
            return _pixels[(y * Width) + x];
        }
    }

    /// <summary>Reads a picture file. Pixels that are at least half transparent are left out.</summary>
    /// <param name="path">The file to read.</param>
    /// <returns>The stamp.</returns>
    /// <exception cref="InvalidDataException">The file is not a picture, all of it is transparent, or it has more than <see cref="MaxPixels"/> pixels.</exception>
    public static PixelStamp Load(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        using var stream = File.OpenRead(path);
        using var bitmap = ImageFile.DecodeRgba(stream, MaxPixels);
        var source = bitmap.GetPixelSpan();
        var pixels = new uint?[bitmap.Width * bitmap.Height];
        for (var i = 0; i < pixels.Length; i++)
        {
            var o = i * 4;
            if (source[o + 3] >= 128)
            {
                pixels[i] = (uint)((source[o] << 16) | (source[o + 1] << 8) | source[o + 2]);
            }
        }

        return Array.TrueForAll(pixels, pixel => pixel is null)
            ? throw new InvalidDataException("The whole picture is transparent.")
            : new PixelStamp(bitmap.Width, bitmap.Height, pixels);
    }

    /// <summary>The pixels that are not transparent, with the stamp's top-left corner at <paramref name="left"/>, <paramref name="top"/>.</summary>
    public IEnumerable<(int X, int Y, uint? Color)> At(int left, int top)
    {
        for (var i = 0; i < _pixels.Length; i++)
        {
            if (_pixels[i] is { } color)
            {
                yield return (left + (i % Width), top + (i / Width), color);
            }
        }
    }

    // The size of the blocks of one color the picture is made of: every place where the color changes is a multiple of it.
    private static int ScaleOf(int width, int height, ReadOnlySpan<uint?> pixels)
    {
        var scale = Gcd(width, height);
        for (var y = 0; y < height && scale > 1; y++)
        {
            var row = pixels.Slice(y * width, width);
            for (var x = 1; x < width; x++)
            {
                if (row[x] != row[x - 1])
                {
                    scale = Gcd(scale, x);
                }
            }

            if (y > 0 && !row.SequenceEqual(pixels.Slice((y - 1) * width, width)))
            {
                scale = Gcd(scale, y);
            }
        }

        return Math.Min(width, height) / scale >= SmallestSide ? scale : 1;
    }

    private static int Gcd(int a, int b)
    {
        while (b != 0)
        {
            (a, b) = (b, a % b);
        }

        return a;
    }
}
