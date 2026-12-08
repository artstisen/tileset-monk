using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>
/// Where things are on the screen, and what is under a cell. Pure math, so drawing and mouse handling agree and it can be tested.
/// <code>
/// row 0        status bar
/// rows 1..     document view (or tile editor) | separator | panel: tiles, palette, brush, hints
/// row R-2      message
/// row R-1      command line
/// </code>
/// </summary>
public readonly record struct ScreenLayout(int Columns, int Rows, int TileCount, int ColorCount)
{
    public const int PanelWidth = 26;
    public const int TilesPerRow = 8;
    public const int SwatchesPerRow = 12;

    public CellRect View => new(0, 1, Math.Max(1, Columns - PanelWidth - 1), Math.Max(1, Rows - 3));

    public CellRect Panel => new(Math.Max(0, Columns - PanelWidth), 1, PanelWidth, Math.Max(1, Rows - 3));

    public int SeparatorColumn => View.Right;

    public int MessageRow => Rows - 2;

    public int CommandRow => Rows - 1;

    public int PanelLeft => Panel.X + 1;

    public int TilesTop => Panel.Y + 1;

    // Tile rows are two apart: glyphs fill their cells, so rows right below each other would merge into one picture.
    public int TileInfoRow => TilesTop + (RowsFor(TileCount, TilesPerRow) * 2) - 1;

    public int PaletteHeaderRow => TileInfoRow + 2;

    public int SwatchesTop => PaletteHeaderRow + 1;

    public int BrushRow => SwatchesTop + RowsFor(ColorCount, SwatchesPerRow) + 1;

    public int HintsTop => BrushRow + 2;

    /// <summary>The cell of a tile's glyph in the panel; its brackets are one cell to each side.</summary>
    public (int Column, int Row) TileCell(int tile) => (PanelLeft + ((tile % TilesPerRow) * 3) + 1, TilesTop + ((tile / TilesPerRow) * 2));

    /// <summary>The first of a swatch's two cells.</summary>
    public (int Column, int Row) SwatchCell(int color) => (PanelLeft + ((color % SwatchesPerRow) * 2), SwatchesTop + (color / SwatchesPerRow));

    public int? TileAt(int column, int row)
    {
        var x = column - PanelLeft;
        var y = row - TilesTop;
        if (x < 0 || y < 0 || x >= TilesPerRow * 3)
        {
            return null;
        }

        if (y % 2 != 0)
        {
            return null;
        }

        var tile = (y / 2 * TilesPerRow) + (x / 3);
        return tile < TileCount ? tile : null;
    }

    public int? SwatchAt(int column, int row)
    {
        var x = column - PanelLeft;
        var y = row - SwatchesTop;
        if (x < 0 || y < 0 || x >= SwatchesPerRow * 2)
        {
            return null;
        }

        var color = (y * SwatchesPerRow) + (x / 2);
        return color < ColorCount && y < RowsFor(ColorCount, SwatchesPerRow) ? color : null;
    }

    /// <summary>
    /// The tile editor's pixel grid in the view: each tile pixel is a block twice as wide as high (cells are about half as wide as
    /// high, so blocks look square), as large as fits.
    /// </summary>
    public EditorGrid Editor(int tileWidth, int tileHeight)
    {
        var view = View;
        var height = Math.Max(1, (view.Height - 4) / tileHeight);
        height = Math.Min(height, Math.Max(1, (view.Width - 30) / (tileWidth * 2)));
        return new EditorGrid(view.X + 2, view.Y + 2, height * 2, height, tileWidth, tileHeight);
    }

    private static int RowsFor(int count, int perRow) => (count + perRow - 1) / perRow;
}

/// <summary>The tile editor's grid of pixel blocks.</summary>
public readonly record struct EditorGrid(int Left, int Top, int BlockWidth, int BlockHeight, int TileWidth, int TileHeight)
{
    public int Right => Left + (TileWidth * BlockWidth);

    public int Bottom => Top + (TileHeight * BlockHeight);

    public CellRect Block(int x, int y) => new(Left + (x * BlockWidth), Top + (y * BlockHeight), BlockWidth, BlockHeight);

    public (int X, int Y)? PixelAt(int column, int row)
    {
        if (column < Left || row < Top || column >= Right || row >= Bottom)
        {
            return null;
        }

        return ((column - Left) / BlockWidth, (row - Top) / BlockHeight);
    }
}
