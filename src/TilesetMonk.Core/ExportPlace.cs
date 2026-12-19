namespace TilesetMonk;

/// <summary>How an export is laid out: what is drawn, the size of the picture and where the drawing is in it, in output pixels.</summary>
/// <param name="Document">What to draw: the document, or with a frame only the part of it in the frame, in whole cells.</param>
/// <param name="PixelSize">Output pixels per tile pixel.</param>
/// <param name="Width">The width of the picture.</param>
/// <param name="Height">The height of the picture.</param>
/// <param name="Left">The left edge of <paramref name="Document"/> in the picture; negative when the frame cuts through it.</param>
/// <param name="Top">The top edge of <paramref name="Document"/> in the picture.</param>
/// <param name="EdgeColor">The color around the drawing, as 0xRRGGBB.</param>
internal readonly record struct ExportPlace(TileDocument Document, int PixelSize, long Width, long Height, int Left, int Top, uint EdgeColor)
{
    /// <summary>True when the picture cuts off a part of <see cref="Document"/>.</summary>
    public bool Cuts =>
        Left < 0 || Top < 0 || Left + ((long)Document.Pixels.Width * PixelSize) > Width || Top + ((long)Document.Pixels.Height * PixelSize) > Height;

    /// <summary>The layout of <paramref name="document"/> with <paramref name="options"/>.</summary>
    /// <exception cref="ArgumentException">The drawing does not fit in <see cref="ExportOptions.Size"/>, or is all outside the frame.</exception>
    public static ExportPlace For(TileDocument document, ExportOptions options)
    {
        var width = (long)document.Columns * document.Tileset.Width;
        var height = (long)document.Rows * document.Tileset.Height;
        if (options.Size is not var (exactWidth, exactHeight))
        {
            return new ExportPlace(document, options.PixelSize, width * options.PixelSize, height * options.PixelSize, 0, 0, 0);
        }

        var edge = options.EdgeColor ?? (options.Style == PixelStyle.Square ? MostUsedBackground(document) : options.GroutColor);
        if (options.Corner is var (x, y))
        {
            return InFrame(document, options.PixelSize, (exactWidth, exactHeight), (x, y), edge);
        }

        var size = (int)Math.Min(ExportOptions.MaxPixelSize, Math.Min(exactWidth / width, exactHeight / height));
        if (size < 1)
        {
            throw new ArgumentException(
                $"The drawing has {width} x {height} tile pixels and does not fit in {exactWidth} x {exactHeight}.", nameof(options));
        }

        return new ExportPlace(
            document,
            size,
            exactWidth,
            exactHeight,
            (int)((exactWidth - (width * size)) / 2),
            (int)((exactHeight - (height * size)) / 2),
            edge);
    }

    private static ExportPlace InFrame(TileDocument document, int size, (int Width, int Height) frame, (int X, int Y) corner, uint edge)
    {
        var (first, columns) = CellsIn(corner.X, frame.Width, size, document.Tileset.Width, document.Columns);
        var (firstRow, rows) = CellsIn(corner.Y, frame.Height, size, document.Tileset.Height, document.Rows);
        if (columns < 1 || rows < 1)
        {
            throw new ArgumentException("The frame is outside the drawing.", nameof(corner));
        }

        var cells = new TileCell[columns * rows];
        for (var row = 0; row < rows; row++)
        {
            document.Cells.Slice(((firstRow + row) * document.Columns) + first, columns).CopyTo(cells.AsSpan(row * columns));
        }

        var part = new TileDocument(document.Tileset, document.Palette, columns, rows, cells)
        {
            Outline = document.Outline,
            Pixels = document.Pixels.Part(first, firstRow, columns, rows),
            PixelsVisible = document.PixelsVisible,
        };
        return new ExportPlace(
            part,
            size,
            frame.Width,
            frame.Height,
            ((first * document.Tileset.Width) - corner.X) * size,
            ((firstRow * document.Tileset.Height) - corner.Y) * size,
            edge);
    }

    // The cells, at least partly in the frame, along one side: the first one and how many.
    private static (int First, int Count) CellsIn(int corner, int length, int size, int cell, int count)
    {
        var first = Math.Max(0, (int)Math.Floor((double)corner / cell));
        var end = Math.Min(count, (int)Math.Ceiling((((double)corner * size) + length) / (cell * size)));
        return (first, end - first);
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
