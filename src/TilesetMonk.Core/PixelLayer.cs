namespace TilesetMonk;

/// <summary>
/// Pixels drawn over the tiles of a document, one for each tile pixel: each has a color (0xRRGGBB, not a palette color) or is
/// transparent, so the tile shows. Immutable: <see cref="With"/> returns a copy that shares the cells it did not change, so a layer
/// costs little to keep for undo, and a cell that is the same object has the same pixels.
/// </summary>
public sealed class PixelLayer
{
    // Marks a pixel that has a color; 0 is transparent.
    private const uint Opaque = 0xFF000000;

    // By row and column of cells: the pixels of each cell, row by row. A cell, or a row of cells, without any pixel is null.
    private readonly uint[]?[]?[] _rows;

    /// <summary>Creates a transparent layer for a grid of cells.</summary>
    /// <param name="columns">The number of columns of cells.</param>
    /// <param name="rows">The number of rows of cells.</param>
    /// <param name="cellWidth">The width of a tile in pixels.</param>
    /// <param name="cellHeight">The height of a tile in pixels.</param>
    public PixelLayer(int columns, int rows, int cellWidth, int cellHeight)
        : this(columns, rows, cellWidth, cellHeight, NewRows(rows))
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(cellWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(cellHeight, 1);
    }

    private PixelLayer(int columns, int rows, int cellWidth, int cellHeight, uint[]?[]?[] cells)
    {
        Columns = columns;
        Rows = rows;
        CellWidth = cellWidth;
        CellHeight = cellHeight;
        _rows = cells;
    }

    /// <summary>The number of columns of cells.</summary>
    public int Columns { get; }

    /// <summary>The number of rows of cells.</summary>
    public int Rows { get; }

    /// <summary>The width of a cell in pixels.</summary>
    public int CellWidth { get; }

    /// <summary>The height of a cell in pixels.</summary>
    public int CellHeight { get; }

    /// <summary>The width in pixels.</summary>
    public int Width => Columns * CellWidth;

    /// <summary>The height in pixels.</summary>
    public int Height => Rows * CellHeight;

    /// <summary>True when every pixel is transparent.</summary>
    public bool IsEmpty => Array.TrueForAll(_rows, row => row is null);

    /// <summary>The color of a pixel, or null when it is transparent or outside the layer.</summary>
    public uint? this[int x, int y]
    {
        get
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height || Cell(x / CellWidth, y / CellHeight) is not { } cell)
            {
                return null;
            }

            var pixel = cell[((y % CellHeight) * CellWidth) + (x % CellWidth)];
            return pixel == 0 ? null : pixel & 0xFFFFFF;
        }
    }

    /// <summary>
    /// Creates a layer with runs of pixels. The parts of a run outside the layer are left out, and a later run replaces an earlier
    /// one. Much faster than <see cref="With"/> for many pixels.
    /// </summary>
    /// <param name="columns">The number of columns of cells.</param>
    /// <param name="rows">The number of rows of cells.</param>
    /// <param name="cellWidth">The width of a tile in pixels.</param>
    /// <param name="cellHeight">The height of a tile in pixels.</param>
    /// <param name="runs">The pixels.</param>
    /// <returns>The layer.</returns>
    public static PixelLayer FromRuns(int columns, int rows, int cellWidth, int cellHeight, IEnumerable<PixelRun> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);

        // Filled in place, which is safe because no one else has the layer yet.
        var layer = new PixelLayer(columns, rows, cellWidth, cellHeight);
        foreach (var run in runs)
        {
            if (run.Y < 0 || run.Y >= layer.Height)
            {
                continue;
            }

            var end = (int)Math.Min((long)run.X + run.Length, layer.Width);
            var x = Math.Max(run.X, 0);
            while (x < end)
            {
                var row = layer._rows[run.Y / cellHeight] ??= new uint[]?[columns];
                var cell = row[x / cellWidth] ??= new uint[cellWidth * cellHeight];
                var count = Math.Min(end - x, cellWidth - (x % cellWidth));
                cell.AsSpan(((run.Y % cellHeight) * cellWidth) + (x % cellWidth), count).Fill(Opaque | (run.Color & 0xFFFFFF));
                x += count;
            }
        }

        return layer;
    }

    /// <summary>The layer with some pixels changed; pixels outside the layer are left out.</summary>
    /// <param name="pixels">Where, and the new color (null for transparent). A later one replaces an earlier one.</param>
    /// <returns>The changed layer, or this one when nothing changed.</returns>
    public PixelLayer With(IEnumerable<(int X, int Y, uint? Color)> pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        uint[]?[]?[]? rows = null;
        var copies = new Dictionary<(int Column, int Row), uint[]>();
        foreach (var (x, y, color) in pixels)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height)
            {
                continue;
            }

            var place = (Column: x / CellWidth, Row: y / CellHeight);
            var index = ((y % CellHeight) * CellWidth) + (x % CellWidth);
            var value = color is { } set ? Opaque | (set & 0xFFFFFF) : 0;
            if (!copies.TryGetValue(place, out var cell))
            {
                var old = Cell(place.Column, place.Row);
                if ((old is null ? 0 : old[index]) == value)
                {
                    continue;
                }

                cell = old is null ? new uint[CellWidth * CellHeight] : (uint[])old.Clone();
                copies[place] = cell;
            }

            cell[index] = value;
        }

        foreach (var rowOfCells in copies.GroupBy(copy => copy.Key.Row))
        {
            rows ??= (uint[]?[]?[])_rows.Clone();
            var row = rows[rowOfCells.Key] is { } old ? (uint[]?[])old.Clone() : new uint[]?[Columns];
            foreach (var (place, cell) in rowOfCells)
            {
                row[place.Column] = Array.TrueForAll(cell, pixel => pixel == 0) ? null : cell;
            }

            rows[rowOfCells.Key] = Array.TrueForAll(row, cell => cell is null) ? null : row;
        }

        return rows is null ? this : new PixelLayer(Columns, Rows, CellWidth, CellHeight, rows);
    }

    /// <summary>
    /// The layer for another grid or tile size: every pixel keeps its place, counted from the top-left, and those outside the new
    /// grid are left out.
    /// </summary>
    public PixelLayer Resized(int columns, int rows, int cellWidth, int cellHeight) =>
        (columns, rows, cellWidth, cellHeight) == (Columns, Rows, CellWidth, CellHeight)
            ? this
            : FromRuns(columns, rows, cellWidth, cellHeight, Runs());

    /// <summary>The layer of a part of the cells, which it shares.</summary>
    internal PixelLayer Part(int column, int row, int columns, int rows) =>
        new(columns, rows, CellWidth, CellHeight, [.. _rows.Skip(row).Take(rows).Select(cells =>
            cells?[column..(column + columns)] is { } part && Array.Exists(part, cell => cell is not null) ? part : null)]);

    /// <summary>The pixels that have a color, as runs of one color, from the top-left row by row.</summary>
    public IEnumerable<PixelRun> Runs()
    {
        for (var y = 0; y < Height; y++)
        {
            if (_rows[y / CellHeight] is not { } row)
            {
                // Nothing in this row of cells.
                y += CellHeight - 1;
                continue;
            }

            var start = 0;
            uint color = 0;
            for (var x = 0; x <= Width; x++)
            {
                var pixel = x < Width && row[x / CellWidth] is { } cell ? cell[((y % CellHeight) * CellWidth) + (x % CellWidth)] : 0;
                if (pixel == color)
                {
                    continue;
                }

                if (color != 0)
                {
                    yield return new PixelRun(start, y, x - start, color & 0xFFFFFF);
                }

                (start, color) = (x, pixel);
            }
        }
    }

    // The pixels of a cell, row by row: 0 for transparent, or the color with the top byte set. Null when it has none.
    internal uint[]? Cell(int column, int row) => _rows[row]?[column];

    private static uint[]?[]?[] NewRows(int rows)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        return new uint[]?[]?[rows];
    }
}
