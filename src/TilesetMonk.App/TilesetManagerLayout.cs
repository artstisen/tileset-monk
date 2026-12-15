using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>
/// Where the tileset manager draws in the view: the tileset shown at the left and a tileset to take tiles from at the right, as
/// two grids of large tiles (two columns and one row a tile pixel, so the pixels are about square) with the number under each,
/// and the buttons under them: for the tile selected, then for the tileset, wrapped onto more rows when the view is narrow. Each
/// grid has the tile size of its tileset and scrolls by rows on its own, and stops above the buttons.
/// </summary>
/// <param name="View">The view the manager fills.</param>
/// <param name="TileWidth">The width of a tile of the tileset shown, in pixels.</param>
/// <param name="TileHeight">The height of a tile of the tileset shown, in pixels.</param>
/// <param name="Count">The tiles of the tileset shown.</param>
/// <param name="SourceTileWidth">The width of a tile of the tileset to take tiles from, in pixels.</param>
/// <param name="SourceTileHeight">The height of a tile of the tileset to take tiles from, in pixels.</param>
/// <param name="SourceCount">The tiles of the tileset to take tiles from.</param>
public readonly record struct TilesetManagerLayout(
    CellRect View,
    int TileWidth,
    int TileHeight,
    int Count,
    int SourceTileWidth,
    int SourceTileHeight,
    int SourceCount)
{
    private static readonly (ManagerButton Button, string Label)[] _tileButtons =
    [
        (ManagerButton.MoveLeft, " < Move "),
        (ManagerButton.MoveRight, " Move > "),
        (ManagerButton.Edit, " Edit "),
        (ManagerButton.AddEmpty, " Add empty "),
        (ManagerButton.Duplicate, " Duplicate "),
        (ManagerButton.FlipHorizontal, " Flip H "),
        (ManagerButton.FlipVertical, " Flip V "),
        (ManagerButton.Invert, " Invert "),
        (ManagerButton.Clear, " Clear "),
        (ManagerButton.Delete, " Delete "),
    ];

    private static readonly (ManagerButton Button, string Label)[] _setButtons =
    [
        (ManagerButton.CopySet, " Copy set "),
        (ManagerButton.DeleteSet, " Delete set "),
    ];

    public int Left => View.X + 2;

    public int Top => View.Y + 1;

    /// <summary>The first column of the right half, with the tileset to take tiles from.</summary>
    public int SourceLeft => Left + HalfWidth;

    /// <summary>The row of the title and Done.</summary>
    public int TitleRow => Top;

    /// <summary>The column of Done (" Done ", 6 wide), at the right of the title row.</summary>
    public int DoneColumn => View.X + View.Width - 8;

    /// <summary>The row of the two headings, each with &lt; and &gt; (3 wide) before the text.</summary>
    public int HeadingRow => Top + 2;

    /// <summary>The first row of the two grids.</summary>
    public int GridTop => HeadingRow + 2;

    /// <summary>The row of the hint, the last but one of the view.</summary>
    public int HintRow => View.Y + View.Height - 2;

    /// <summary>The first row of the buttons, right above the hint.</summary>
    public int FirstButtonRow => HintRow - Flow().Last().Row - 1;

    private int HalfWidth => Math.Max(1, (View.Width - 3) / 2);

    // The last column a button may use: buttons wrap before it.
    private int RightEdge => View.X + View.Width - 1;

    public static TilesetManagerLayout For(CellRect view, Tileset tileset, Tileset source) =>
        new(view, tileset.Width, tileset.Height, tileset.Count, source.Width, source.Height, source.Count);

    /// <summary>Columns from one tile to the next in a grid.</summary>
    /// <param name="source">True for the grid of the tileset to take tiles from.</param>
    public int StrideX(bool source) => (2 * (source ? SourceTileWidth : TileWidth)) + 2;

    /// <summary>Rows from one tile to the next in a grid: the tile and the row with its number.</summary>
    public int StrideY(bool source) => (source ? SourceTileHeight : TileHeight) + 1;

    /// <summary>How many tiles a grid row holds.</summary>
    public int PerRow(bool source) => Math.Max(1, (HalfWidth - 1) / StrideX(source));

    /// <summary>How many grid rows show at once: none when the view is too short for one above the buttons.</summary>
    public int VisibleRows(bool source) => Math.Max(0, (FirstButtonRow - 1 - GridTop) / StrideY(source));

    /// <summary>The highest first row a grid scrolls to.</summary>
    public int MaxTop(bool source) =>
        Math.Max(0, (((source ? SourceCount : Count) + PerRow(source) - 1) / PerRow(source)) - VisibleRows(source));

    /// <summary>
    /// Where a tile is drawn: the top-left cell of its pixels, or null when it is scrolled out of view.
    /// </summary>
    /// <param name="source">True for the grid of the tileset to take tiles from.</param>
    /// <param name="index">The tile.</param>
    /// <param name="top">The first grid row shown.</param>
    public (int Column, int Row)? TileCell(bool source, int index, int top)
    {
        var perRow = PerRow(source);
        var row = (index / perRow) - top;
        if (row < 0 || row >= VisibleRows(source))
        {
            return null;
        }

        return ((source ? SourceLeft : Left) + ((index % perRow) * StrideX(source)), GridTop + (row * StrideY(source)));
    }

    /// <summary>The tile under a cell, with the grid it is in, or null.</summary>
    public (bool Source, int Index)? TileAt(int column, int row, int top, int sourceTop)
    {
        var source = column >= SourceLeft;
        var y = row - GridTop;
        if (y < 0 || y >= VisibleRows(source) * StrideY(source))
        {
            return null;
        }

        var x = column - (source ? SourceLeft : Left);
        var tileColumns = 2 * (source ? SourceTileWidth : TileWidth);
        if (x < 0 || x % StrideX(source) >= tileColumns || x / StrideX(source) >= PerRow(source))
        {
            return null;
        }

        var index = (((y / StrideY(source)) + (source ? sourceTop : top)) * PerRow(source)) + (x / StrideX(source));
        return index < (source ? SourceCount : Count) ? (source, index) : null;
    }

    /// <summary>The buttons, from the left with one column between them: the tile buttons, then the tileset buttons on a new row.</summary>
    public IEnumerable<(ManagerButton Button, int Column, int Row, string Label)> Buttons()
    {
        var first = FirstButtonRow;
        return Flow().Select(button => (button.Button, button.Column, first + button.Row, button.Label));
    }

    /// <summary>The button under a cell, or null.</summary>
    public ManagerButton? ButtonAt(int column, int row)
    {
        if (row == TitleRow && column >= DoneColumn && column < DoneColumn + 6)
        {
            return ManagerButton.Done;
        }

        if (row == HeadingRow)
        {
            return ArrowAt(column, Left) switch
            {
                -1 => ManagerButton.PreviousSet,
                1 => ManagerButton.NextSet,
                _ => ArrowAt(column, SourceLeft) switch
                {
                    -1 => ManagerButton.PreviousSource,
                    1 => ManagerButton.NextSource,
                    _ => null,
                },
            };
        }

        foreach (var (button, start, buttonRow, label) in Buttons())
        {
            if (row == buttonRow && column >= start && column < start + label.Length)
            {
                return button;
            }
        }

        return null;
    }

    // The heading's &lt; (-1) and &gt; (1), 3 wide each with a column between them, from the first column of a half.
    private static int ArrowAt(int column, int left) => (column - left) switch
    {
        >= 0 and < 3 => -1,
        >= 4 and < 7 => 1,
        _ => 0,
    };

    // The buttons laid out from the left, with the row counted from the first button row: a button that would pass the view's
    // right edge starts a new row, and the tileset buttons start one of their own.
    private IEnumerable<(ManagerButton Button, int Column, int Row, string Label)> Flow()
    {
        var row = 0;
        foreach (var buttons in new[] { _tileButtons, _setButtons })
        {
            var column = Left;
            foreach (var (button, label) in buttons)
            {
                if (column > Left && column + label.Length - 1 > RightEdge)
                {
                    row++;
                    column = Left;
                }

                yield return (button, column, row, label);
                column += label.Length + 1;
            }

            row++;
        }
    }
}
