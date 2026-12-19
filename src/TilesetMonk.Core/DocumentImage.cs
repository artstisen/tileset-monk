namespace TilesetMonk;

/// <summary>
/// A picture of a document (or of a part of its cells) for the screen, in the square style of the PNG export: <see cref="PixelSize"/>
/// pixels a tile pixel, with the outline and the pixel layer when they are visible. <see cref="Update(TileDocument)"/> draws again only the cells that changed since
/// the last drawing, so a paint stroke costs a few cells. Mutable and not thread-safe, as <see cref="TileDocument"/>.
/// </summary>
public sealed class DocumentImage
{
    /// <summary>The largest width or height, in pixels.</summary>
    public const int MaxSide = 16384;

    /// <summary>The most pixels in all (64 million, 256 MB).</summary>
    public const long MaxPixels = 64L * 1024 * 1024;

    private readonly Dictionary<int, IReadOnlyList<PixelRect>> _strips = [];
    private uint[] _pixels = [];
    private TileCell[] _drawn = [];

    // The pixel layer's cells as drawn: the same object has the same pixels.
    private uint[]?[] _drawnPixels = [];
    private Tileset? _tileset;
    private Palette? _palette;
    private TileOutline? _outline;

    /// <summary>Makes the picture of <paramref name="cells"/> of <paramref name="document"/> (all of them when null).</summary>
    /// <param name="document">The document.</param>
    /// <param name="pixelSize">Picture pixels a tile pixel, 1 to <see cref="ExportOptions.MaxPixelSize"/>.</param>
    /// <param name="cells">The cells to draw (column, row, columns, rows), within the document; null for all.</param>
    /// <exception cref="ArgumentException">The picture would be larger than <see cref="MaxSide"/> or <see cref="MaxPixels"/>.</exception>
    public DocumentImage(TileDocument document, int pixelSize, (int Column, int Row, int Columns, int Rows)? cells = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentOutOfRangeException.ThrowIfLessThan(pixelSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pixelSize, ExportOptions.MaxPixelSize);
        var region = cells ?? (0, 0, document.Columns, document.Rows);
        if (region.Column < 0 || region.Row < 0 || region.Columns < 1 || region.Rows < 1
            || region.Column + region.Columns > document.Columns || region.Row + region.Rows > document.Rows)
        {
            throw new ArgumentOutOfRangeException(nameof(cells), region, "The cells must lie within the document.");
        }

        if (!Fits(region.Columns, region.Rows, document.Tileset, pixelSize))
        {
            throw new ArgumentException(
                $"A picture of {region.Columns} x {region.Rows} cells at {pixelSize} pixels a tile pixel is too large.", nameof(pixelSize));
        }

        PixelSize = pixelSize;
        Cells = region;
        Width = region.Columns * document.Tileset.Width * pixelSize;
        Height = region.Rows * document.Tileset.Height * pixelSize;
        Update(document);
    }

    /// <summary>Picture pixels a tile pixel.</summary>
    public int PixelSize { get; }

    /// <summary>The cells drawn: first column and row, and how many.</summary>
    public (int Column, int Row, int Columns, int Rows) Cells { get; }

    /// <summary>The width in pixels.</summary>
    public int Width { get; private set; }

    /// <summary>The height in pixels.</summary>
    public int Height { get; private set; }

    /// <summary>The pixels as 0xRRGGBB, row by row.</summary>
    public ReadOnlySpan<uint> Pixels => _pixels;

    /// <summary>
    /// The largest pixel size up to <paramref name="wanted"/> whose picture of <paramref name="columns"/> x <paramref name="rows"/>
    /// cells fits the limits, or 0 when not even 1 fits (then draw a part of the cells).
    /// </summary>
    public static int PixelSizeFor(int columns, int rows, Tileset tileset, int wanted)
    {
        ArgumentNullException.ThrowIfNull(tileset);
        for (var size = Math.Min(wanted, ExportOptions.MaxPixelSize); size >= 1; size--)
        {
            if (Fits(columns, rows, tileset, size))
            {
                return size;
            }
        }

        return 0;
    }

    /// <summary>
    /// The pixel size that shows an outline of <paramref name="width"/> (a part of a tile pixel) at least one pixel thick, as the
    /// export does: 1 / width, rounded up, at most <see cref="ExportOptions.MaxPixelSize"/>.
    /// </summary>
    public static int PixelSizeForOutline(double width)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        return (int)Math.Clamp(Math.Ceiling((1 / width) - 1e-9), 1, ExportOptions.MaxPixelSize);
    }

    /// <summary>
    /// Brings the picture in line with <paramref name="document"/>: only the cells that changed are drawn again, or all of them
    /// when the tiles, the colors or the outline changed. Returns true when any pixel may have changed.
    /// </summary>
    /// <exception cref="ArgumentException">The document has fewer cells than the picture shows, or tiles of another size.</exception>
    public bool Update(TileDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Update(document, document.Palette, document.Outline);
    }

    /// <summary>
    /// As <see cref="Update(TileDocument)"/>, with other colors or another outline than the document's: a color being chosen,
    /// shown before it is used. <paramref name="palette"/> needs as many colors as the document's palette.
    /// <paramref name="pixels"/> is a pixel layer to show in place of the document's, such as one with a stamp being moved over it;
    /// null for the document's own, when it is visible.
    /// </summary>
    public bool Update(TileDocument document, Palette palette, TileOutline outline, PixelLayer? pixels = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(palette);
        ArgumentNullException.ThrowIfNull(outline);
        if (palette.Count < document.Palette.Count)
        {
            throw new ArgumentException("The palette has fewer colors than the document's.", nameof(palette));
        }

        var (firstColumn, firstRow, columns, rows) = Cells;
        if (firstColumn + columns > document.Columns || firstRow + rows > document.Rows)
        {
            throw new ArgumentException("The document has fewer cells than the picture shows; make a new picture.", nameof(document));
        }

        var tileset = document.Tileset;
        if (_tileset is not null && (tileset.Width != _tileset.Width || tileset.Height != _tileset.Height))
        {
            throw new ArgumentException("The tiles have another size; make a new picture.", nameof(document));
        }

        var all = !ReferenceEquals(tileset, _tileset) || !ReferenceEquals(palette, _palette) || outline != _outline;
        if (all)
        {
            // The strips are kept by tile; another tileset or outline (its width) makes other strips.
            if (!ReferenceEquals(tileset, _tileset) || outline != _outline)
            {
                _strips.Clear();
            }

            _tileset = tileset;
            _palette = palette;
            _outline = outline;
            Width = columns * tileset.Width * PixelSize;
            Height = rows * tileset.Height * PixelSize;
            if (_pixels.Length != Width * Height)
            {
                _pixels = new uint[Width * Height];
                _drawn = new TileCell[columns * rows];
                _drawnPixels = new uint[]?[columns * rows];
            }
        }

        var layer = pixels ?? (document.PixelsVisible ? document.Pixels : null);
        var changed = false;
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var cell = document[firstColumn + column, firstRow + row];
                var index = (row * columns) + column;
                var cellPixels = layer?.Cell(firstColumn + column, firstRow + row);
                if (all || _drawn[index] != cell || !ReferenceEquals(_drawnPixels[index], cellPixels))
                {
                    DrawCell(cell, column, row);
                    DrawPixels(cellPixels, column, row);
                    _drawn[index] = cell;
                    _drawnPixels[index] = cellPixels;
                    changed = true;
                }
            }
        }

        return changed;
    }

    // The outline strips of a tile at a pixel size, as the PNG export draws them in the square style: a line at least one output
    // pixel thick.
    internal static IReadOnlyList<PixelRect> OutlineStrips(TileMask mask, int pixelSize, double width) =>
        mask.Outline(Math.Min(TileOutline.MaxWidth, OutlineThickness(pixelSize, width) / pixelSize));

    internal static double OutlineThickness(int pixelSize, double width) => Math.Max(1, Math.Round(width * pixelSize));

    private static bool Fits(int columns, int rows, Tileset tileset, int size)
    {
        long width = (long)columns * tileset.Width * size;
        long height = (long)rows * tileset.Height * size;
        return width <= MaxSide && height <= MaxSide && width * height <= MaxPixels;
    }

    private void DrawCell(TileCell cell, int column, int row)
    {
        var tileset = _tileset!;
        var palette = _palette!;
        var size = PixelSize;
        var mask = tileset[cell.Tile].Mask;
        var left = column * tileset.Width * size;
        var top = row * tileset.Height * size;
        Fill(left, top, tileset.Width * size, tileset.Height * size, palette[cell.Background]);
        if (cell.Foreground != cell.Background)
        {
            var foreground = palette[cell.Foreground];
            for (var y = 0; y < mask.Height; y++)
            {
                for (var x = 0; x < mask.Width; x++)
                {
                    if (mask[x, y])
                    {
                        Fill(left + (x * size), top + (y * size), size, size, foreground);
                    }
                }
            }
        }

        var outline = _outline!;
        if (!outline.Visible || mask.SetCount == 0)
        {
            return;
        }

        if (!_strips.TryGetValue(cell.Tile, out var strips))
        {
            strips = OutlineStrips(mask, size, outline.Width);
            _strips[cell.Tile] = strips;
        }

        foreach (var strip in strips)
        {
            // Edges are rounded to whole pixels as a drawing without smoothing does (the PNG export draws the same way).
            var x0 = Round(left + (strip.X * size));
            var y0 = Round(top + (strip.Y * size));
            var x1 = Round(left + ((strip.X + strip.Width) * size));
            var y1 = Round(top + ((strip.Y + strip.Height) * size));
            Fill(x0, y0, x1 - x0, y1 - y0, outline.Color);
        }
    }

    private void DrawPixels(uint[]? pixels, int column, int row)
    {
        if (pixels is null)
        {
            return;
        }

        var (width, height) = (_tileset!.Width, _tileset.Height);
        for (var i = 0; i < pixels.Length; i++)
        {
            if (pixels[i] != 0)
            {
                Fill(
                    ((column * width) + (i % width)) * PixelSize,
                    ((row * height) + (i / width)) * PixelSize,
                    PixelSize,
                    PixelSize,
                    pixels[i] & 0xFFFFFF);
            }
        }
    }

    private static int Round(double value) => (int)Math.Floor(value + 0.5);

    private void Fill(int left, int top, int width, int height, uint color)
    {
        for (var y = top; y < top + height; y++)
        {
            _pixels.AsSpan((y * Width) + left, width).Fill(color);
        }
    }
}
