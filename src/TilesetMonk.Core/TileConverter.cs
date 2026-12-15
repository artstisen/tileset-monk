using System.Globalization;

namespace TilesetMonk;

/// <summary>
/// Turns a picture into a <see cref="TileDocument"/>. The picture is scaled so each cell covers tile-width x tile-height samples
/// (3 x 5 by default), a palette is picked from the samples, and each cell gets the tile and the two palette colors that
/// reproduce its samples best (the smallest total <see cref="ColorMath.Distance(uint, uint)"/>). A tile with a shape never gets
/// two colors that look the same (<see cref="TileCell.WithVisibleShape"/>).
/// </summary>
public static class TileConverter
{
    /// <summary>
    /// The most samples a conversion works with (columns x tile width x rows x tile height), so a large grid of large tiles cannot
    /// overflow or take gigabytes of memory; 25 million is a 4096 x 1220 grid of 3 x 5 tiles.
    /// </summary>
    public const int MaxSamples = 25_000_000;

    /// <summary>
    /// The number of rows that keeps a picture's proportions with square tile pixels: a cell is as wide as the tile width and as
    /// high as the tile height.
    /// </summary>
    /// <param name="imageWidth">The picture width in pixels.</param>
    /// <param name="imageHeight">The picture height in pixels.</param>
    /// <param name="columns">The number of columns.</param>
    /// <param name="tileset">The tileset, for the tile size.</param>
    /// <returns>The number of rows, at least 1.</returns>
    public static int RowsFor(int imageWidth, int imageHeight, int columns, Tileset tileset)
    {
        ArgumentNullException.ThrowIfNull(tileset);
        ArgumentOutOfRangeException.ThrowIfLessThan(imageWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(imageHeight, 1);
        var rows = (double)columns * tileset.Width * imageHeight / ((double)imageWidth * tileset.Height);
        return Math.Clamp((int)Math.Round(rows, MidpointRounding.AwayFromZero), 1, TileDocument.MaxSize);
    }

    /// <summary>
    /// The samples a conversion fits the tiles to: the picture scaled to tile-width x tile-height samples a cell, with any
    /// <see cref="ConversionOptions.Preprocessing"/> applied.
    /// </summary>
    /// <param name="image">The picture.</param>
    /// <param name="tileset">The tiles, for the tile size.</param>
    /// <param name="options">The grid size and the preprocessing.</param>
    /// <returns>The samples, columns x tile width wide and rows x tile height high.</returns>
    public static RgbImage Samples(RgbImage image, Tileset tileset, ConversionOptions options)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(tileset);
        ArgumentNullException.ThrowIfNull(options);
        var (columns, rows) = GridFor(image, tileset, options);
        var width = columns * tileset.Width;
        var height = rows * tileset.Height;
        return new RgbImage(width, height, Preprocessor.Apply(Resampler.Box(image, width, height), width, height, options.Preprocessing));
    }

    /// <summary>Applies preprocessing to samples, as <see cref="Samples"/> does after scaling.</summary>
    /// <param name="samples">The samples, without preprocessing.</param>
    /// <param name="settings">The preprocessing.</param>
    /// <returns>New samples of the same size.</returns>
    public static RgbImage Preprocess(RgbImage samples, Preprocessing settings)
    {
        ArgumentNullException.ThrowIfNull(samples);
        return new RgbImage(samples.Width, samples.Height, Preprocessor.Apply(samples.Pixels, samples.Width, samples.Height, settings));
    }

    /// <summary>Converts a picture.</summary>
    /// <param name="image">The picture.</param>
    /// <param name="tileset">The tiles to use.</param>
    /// <param name="options">The grid size and palette settings.</param>
    /// <returns>A new document.</returns>
    public static TileDocument Convert(RgbImage image, Tileset tileset, ConversionOptions options)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(tileset);
        ArgumentNullException.ThrowIfNull(options);
        if (options.TileCount is < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.TileCount, "The tile count must be at least 1.");
        }

        var (columns, rows) = GridFor(image, tileset, options);
        var tw = tileset.Width;
        var th = tileset.Height;
        var samples = Samples(image, tileset, options).Pixels.ToArray();
        var palette = options.Palette ?? PaletteFitter.Fit(samples, options.PaletteSize);

        var masks = tileset.Tiles.Take(options.TileCount ?? tileset.Count).Select(t => t.Mask).ToArray();
        var cells = new TileCell[columns * rows];

        // Rows are independent, and each writes only its own cells.
        Parallel.For(0, rows, row =>
        {
            var cellSamples = new uint[tw * th];
            for (var column = 0; column < columns; column++)
            {
                for (var y = 0; y < th; y++)
                {
                    for (var x = 0; x < tw; x++)
                    {
                        cellSamples[(y * tw) + x] = samples[((((row * th) + y) * columns * tw) + (column * tw)) + x];
                    }
                }

                cells[(row * columns) + column] = FitCell(cellSamples, masks, palette).Cell;
            }
        });

        return new TileDocument(tileset, palette, columns, rows, cells);
    }

    private static (int Columns, int Rows) GridFor(RgbImage image, Tileset tileset, ConversionOptions options)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Columns, 1, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.Columns, TileDocument.MaxSize, nameof(options));
        var rows = options.Rows ?? RowsFor(image.Width, image.Height, options.Columns, tileset);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rows, TileDocument.MaxSize, nameof(options));

        // The scaling also keeps every picture row at the new width, in three floats a sample.
        long width = (long)options.Columns * tileset.Width;
        var samples = width * rows * tileset.Height;
        if (samples > MaxSamples || image.Height * width * 3 > int.MaxValue)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"A grid of {options.Columns} x {rows} cells needs {samples:N0} samples; at most {MaxSamples:N0} fit. Choose fewer columns or rows."),
                nameof(options));
        }

        return (options.Columns, rows);
    }

    /// <summary>
    /// Finds the tile and colors that reproduce one cell's samples best. For each tile, the colors are the palette colors nearest to
    /// the average of the samples under its set pixels and under its clear pixels; the tile with the smallest error wins
    /// (the lowest index on a tie).
    /// </summary>
    /// <param name="samples">The cell's samples as 0xRRGGBB, row by row, one per tile pixel.</param>
    /// <param name="tileset">The tiles to choose from; the pixel count of a tile must match <paramref name="samples"/>.</param>
    /// <param name="palette">The colors to choose from.</param>
    /// <returns>The best cell.</returns>
    public static TileCell FitCell(ReadOnlySpan<uint> samples, Tileset tileset, Palette palette)
    {
        ArgumentNullException.ThrowIfNull(tileset);
        ArgumentNullException.ThrowIfNull(palette);
        if (samples.Length != tileset.Width * tileset.Height)
        {
            throw new ArgumentException($"Expected {tileset.Width * tileset.Height} samples, got {samples.Length}.", nameof(samples));
        }

        return FitCell(samples, [.. tileset.Tiles.Select(t => t.Mask)], palette).Cell;
    }

    // The best cell and its error (the summed distance of the samples from the colors of their pixels).
    internal static (TileCell Cell, long Error) FitCell(ReadOnlySpan<uint> samples, TileMask[] masks, Palette palette)
    {
        var best = default(TileCell);
        var bestError = long.MaxValue;
        for (var t = 0; t < masks.Length; t++)
        {
            var mask = masks[t];
            long onR = 0, onG = 0, onB = 0, offR = 0, offG = 0, offB = 0;
            for (var i = 0; i < samples.Length; i++)
            {
                var s = samples[i];
                if (mask.IsSet(i))
                {
                    onR += (s >> 16) & 0xFF;
                    onG += (s >> 8) & 0xFF;
                    onB += s & 0xFF;
                }
                else
                {
                    offR += (s >> 16) & 0xFF;
                    offG += (s >> 8) & 0xFF;
                    offB += s & 0xFF;
                }
            }

            var on = mask.SetCount;
            var off = samples.Length - on;

            // An empty or full tile has one color; both indexes get it, so a later recolor of either looks the same.
            var background = off > 0 ? Nearest(palette, offR, offG, offB, off) : Nearest(palette, onR, onG, onB, on);
            var foreground = on > 0 ? Nearest(palette, onR, onG, onB, on) : background;

            // A tile with a shape in one color would look empty, so it gets a different foreground. The error below is counted with
            // that color, so a tile whose shape would stand out wrongly loses to a better one (an empty tile in a flat area).
            if (on > 0 && off > 0 && palette[foreground] == palette[background])
            {
                foreground = palette.Contrasting(background);
            }

            long error = 0;
            var fg = palette[foreground];
            var bg = palette[background];
            for (var i = 0; i < samples.Length && error < bestError; i++)
            {
                error += ColorMath.Distance(samples[i], mask.IsSet(i) ? fg : bg);
            }

            if (error < bestError)
            {
                bestError = error;
                best = new TileCell(t, foreground, background);
            }
        }

        return (best, bestError);
    }

    private static byte Nearest(Palette palette, long r, long g, long b, int count) =>
        palette.Nearest((int)((r + (count / 2)) / count), (int)((g + (count / 2)) / count), (int)((b + (count / 2)) / count));
}
