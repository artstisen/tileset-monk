namespace TilesetMonk;

/// <summary>How an export is laid out: the size of the picture and where the drawing is in it, in output pixels.</summary>
/// <param name="PixelSize">Output pixels per tile pixel.</param>
/// <param name="Width">The width of the picture.</param>
/// <param name="Height">The height of the picture.</param>
/// <param name="Left">The drawing's left edge in the picture.</param>
/// <param name="Top">The drawing's top edge in the picture.</param>
/// <param name="EdgeColor">The color around the drawing, as 0xRRGGBB.</param>
internal readonly record struct ExportPlace(int PixelSize, long Width, long Height, int Left, int Top, uint EdgeColor)
{
    /// <summary>The layout of <paramref name="document"/> with <paramref name="options"/>.</summary>
    /// <exception cref="ArgumentException">The drawing does not fit in <see cref="ExportOptions.Size"/>.</exception>
    public static ExportPlace For(TileDocument document, ExportOptions options)
    {
        var width = (long)document.Columns * document.Tileset.Width;
        var height = (long)document.Rows * document.Tileset.Height;
        if (options.Size is not var (exactWidth, exactHeight))
        {
            return new ExportPlace(options.PixelSize, width * options.PixelSize, height * options.PixelSize, 0, 0, 0);
        }

        var size = (int)Math.Min(ExportOptions.MaxPixelSize, Math.Min(exactWidth / width, exactHeight / height));
        if (size < 1)
        {
            throw new ArgumentException(
                $"The drawing has {width} x {height} tile pixels and does not fit in {exactWidth} x {exactHeight}.", nameof(options));
        }

        return new ExportPlace(
            size,
            exactWidth,
            exactHeight,
            (int)((exactWidth - (width * size)) / 2),
            (int)((exactHeight - (height * size)) / 2),
            options.EdgeColor ?? (options.Style == PixelStyle.Square ? MostUsedBackground(document) : options.GroutColor));
    }

    private static uint MostUsedBackground(TileDocument document)
    {
        var counts = new int[document.Palette.Count];
        foreach (var cell in document.Cells)
        {
            counts[cell.Background]++;
        }

        return document.Palette[Array.IndexOf(counts, counts.Max())];
    }
}
