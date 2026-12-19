namespace TilesetMonk;

/// <summary>
/// A picture made of tiles: a grid of <see cref="TileCell"/>s with the tileset and palette they refer to.
/// The converter makes one from an image; the editor changes cells, tiles and colors; the exporters draw it.
/// Not thread-safe.
/// </summary>
public sealed class TileDocument
{
    /// <summary>The most columns or rows a document can have.</summary>
    public const int MaxSize = 4096;

    private readonly TileCell[] _cells;

    /// <summary>Creates a document with every cell showing tile 0 in palette color 0.</summary>
    /// <param name="tileset">The tiles.</param>
    /// <param name="palette">The colors.</param>
    /// <param name="columns">The number of columns, 1 to <see cref="MaxSize"/>.</param>
    /// <param name="rows">The number of rows, 1 to <see cref="MaxSize"/>.</param>
    public TileDocument(Tileset tileset, Palette palette, int columns, int rows)
        : this(tileset, palette, columns, rows, null)
    {
    }

    /// <summary>Creates a document from cells, row by row from the top-left.</summary>
    /// <param name="tileset">The tiles.</param>
    /// <param name="palette">The colors.</param>
    /// <param name="columns">The number of columns, 1 to <see cref="MaxSize"/>.</param>
    /// <param name="rows">The number of rows, 1 to <see cref="MaxSize"/>.</param>
    /// <param name="cells">Exactly <paramref name="columns"/> x <paramref name="rows"/> cells, each within the tileset and palette.</param>
    public TileDocument(Tileset tileset, Palette palette, int columns, int rows, ReadOnlySpan<TileCell> cells)
        : this(tileset, palette, columns, rows, cells.ToArray())
    {
    }

    private TileDocument(Tileset tileset, Palette palette, int columns, int rows, TileCell[]? cells)
    {
        ArgumentNullException.ThrowIfNull(tileset);
        ArgumentNullException.ThrowIfNull(palette);
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(columns, MaxSize);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rows, MaxSize);
        Columns = columns;
        Rows = rows;
        _cells = cells ?? new TileCell[columns * rows];
        if (_cells.Length != columns * rows)
        {
            throw new ArgumentException($"Expected {columns * rows} cells for {columns}x{rows}, got {_cells.Length}.", nameof(cells));
        }

        foreach (var cell in _cells)
        {
            CheckCell(cell, tileset, palette, nameof(cells));
        }

        Tileset = tileset;
        Palette = palette;
        Pixels = new PixelLayer(columns, rows, tileset.Width, tileset.Height);
    }

    /// <summary>The number of columns.</summary>
    public int Columns { get; }

    /// <summary>The number of rows.</summary>
    public int Rows { get; }

    /// <summary>The cells, row by row from the top-left.</summary>
    public ReadOnlySpan<TileCell> Cells => _cells;

    /// <summary>The tiles. A new tileset must have as many tiles as the cells use (tiles may change size).</summary>
    public Tileset Tileset
    {
        get;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            var used = _cells.Length == 0 ? 0 : _cells.Max(c => c.Tile) + 1;
            if (value.Count < used)
            {
                throw new ArgumentException($"The cells use {used} tiles; the new tileset has {value.Count}.", nameof(value));
            }

            var resized = field is not null && (value.Width != field.Width || value.Height != field.Height);
            field = value;
            if (resized)
            {
                Pixels = Pixels.Resized(Columns, Rows, value.Width, value.Height);
            }
        }
    }

    /// <summary>The colors. A new palette must have as many colors as the cells use.</summary>
    public Palette Palette
    {
        get;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            var used = _cells.Length == 0 ? 0 : _cells.Max(c => Math.Max(c.Foreground, c.Background)) + 1;
            if (value.Count < used)
            {
                throw new ArgumentException($"The cells use {used} colors; the new palette has {value.Count}.", nameof(value));
            }

            field = value;
        }
    }

    /// <summary>The outline drawn along the inside edge of every tile's shape; <see cref="TileOutline.Hidden"/> by default.</summary>
    public TileOutline Outline
    {
        get;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = TileOutline.Hidden;

    /// <summary>The pixels drawn over the tiles, transparent at first. It always has the grid and the tile size of the document.</summary>
    /// <exception cref="ArgumentException">The layer is for another grid or tile size.</exception>
    public PixelLayer Pixels
    {
        get;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if ((value.Columns, value.Rows, value.CellWidth, value.CellHeight) != (Columns, Rows, Tileset.Width, Tileset.Height))
            {
                throw new ArgumentException("The pixel layer is for another grid or tile size.", nameof(value));
            }

            field = value;
        }
    }

    /// <summary>False to leave the pixel layer out, on screen and in exports.</summary>
    public bool PixelsVisible { get; set; } = true;

    /// <summary>Gets or sets a cell. A new cell must refer to a tile and colors that exist.</summary>
    /// <param name="column">The column, from the left.</param>
    /// <param name="row">The row, from the top.</param>
    public TileCell this[int column, int row]
    {
        get => _cells[Index(column, row)];
        set
        {
            var index = Index(column, row);
            CheckCell(value, Tileset, Palette, nameof(value));
            _cells[index] = value;
        }
    }

    /// <summary>Returns an independent copy (tileset and palette are immutable and shared), for undo.</summary>
    /// <returns>The copy.</returns>
    public TileDocument Clone() => new(Tileset, Palette, Columns, Rows, (TileCell[])_cells.Clone())
    {
        Outline = Outline,
        Pixels = Pixels,
        PixelsVisible = PixelsVisible,
    };

    private static void CheckCell(TileCell cell, Tileset tileset, Palette palette, string parameter)
    {
        if (cell.Tile < 0 || cell.Tile >= tileset.Count)
        {
            throw new ArgumentException($"Tile {cell.Tile} does not exist; the tileset has {tileset.Count}.", parameter);
        }

        if (cell.Foreground >= palette.Count || cell.Background >= palette.Count)
        {
            throw new ArgumentException(
                $"Colors {cell.Foreground}/{cell.Background} do not exist; the palette has {palette.Count}.", parameter);
        }
    }

    private int Index(int column, int row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, Columns);
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Rows);
        return (row * Columns) + column;
    }
}
