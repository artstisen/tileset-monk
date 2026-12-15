using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>A button of the tileset manager.</summary>
public enum ManagerButton
{
    Done,
    PreviousSet,
    NextSet,
    PreviousSource,
    NextSource,
    MoveLeft,
    MoveRight,
    Edit,
    AddEmpty,
    Duplicate,
    FlipHorizontal,
    FlipVertical,
    Invert,
    Clear,
    Delete,
    CopySet,
    DeleteSet,
}

/// <summary>
/// Where the tileset manager draws in the view: the tileset shown at the left and a tileset to take tiles from at the right, as
/// two grids of large tiles (two columns and one row a tile pixel, so the pixels are about square) with the number under each,
/// and two rows of buttons under them: for the tile selected, then for the tileset. Each grid scrolls by rows on its own.
/// </summary>
/// <param name="View">The view the manager fills.</param>
/// <param name="TileWidth">The width of a tile in pixels.</param>
/// <param name="TileHeight">The height of a tile in pixels.</param>
/// <param name="Count">The tiles of the tileset shown.</param>
/// <param name="SourceCount">The tiles of the tileset to take tiles from.</param>
public readonly record struct TilesetManagerLayout(CellRect View, int TileWidth, int TileHeight, int Count, int SourceCount)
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

    private int HalfWidth => Math.Max(1, (View.Width - 3) / 2);

    /// <summary>The row of the title and Done.</summary>
    public int TitleRow => Top;

    /// <summary>The column of Done (" Done ", 6 wide), at the right of the title row.</summary>
    public int DoneColumn => View.X + View.Width - 8;

    /// <summary>The row of the two headings, each with &lt; and &gt; (3 wide) before the text.</summary>
    public int HeadingRow => Top + 2;

    /// <summary>The first row of the two grids.</summary>
    public int GridTop => HeadingRow + 2;

    /// <summary>The row of the buttons for the tile selected, under the grids.</summary>
    public int ButtonRow => View.Y + View.Height - 4;

    /// <summary>The row of the buttons for the tileset, under the tile buttons.</summary>
    public int SetButtonRow => ButtonRow + 1;

    /// <summary>The row of the hint under the buttons.</summary>
    public int HintRow => SetButtonRow + 1;

    /// <summary>Columns from one tile to the next.</summary>
    public int StrideX => (2 * TileWidth) + 2;

    /// <summary>Rows from one tile to the next: the tile and the row with its number.</summary>
    public int StrideY => TileHeight + 1;

    /// <summary>How many tiles a grid row holds.</summary>
    public int PerRow => Math.Max(1, (HalfWidth - 1) / StrideX);

    /// <summary>How many grid rows show at once.</summary>
    public int VisibleRows => Math.Max(1, (ButtonRow - 1 - GridTop) / StrideY);

    public static TilesetManagerLayout For(CellRect view, Tileset tileset, Tileset source) =>
        new(view, tileset.Width, tileset.Height, tileset.Count, source.Count);

    /// <summary>The highest first row a grid of <paramref name="count"/> tiles scrolls to.</summary>
    public int MaxTop(int count) => Math.Max(0, ((count + PerRow - 1) / PerRow) - VisibleRows);

    /// <summary>
    /// Where a tile is drawn: the top-left cell of its pixels, or null when it is scrolled out of view.
    /// </summary>
    /// <param name="source">True for the grid of the tileset to take tiles from.</param>
    /// <param name="index">The tile.</param>
    /// <param name="top">The first grid row shown.</param>
    public (int Column, int Row)? TileCell(bool source, int index, int top)
    {
        var row = (index / PerRow) - top;
        if (row < 0 || row >= VisibleRows)
        {
            return null;
        }

        return ((source ? SourceLeft : Left) + ((index % PerRow) * StrideX), GridTop + (row * StrideY));
    }

    /// <summary>The tile under a cell, with the grid it is in, or null.</summary>
    public (bool Source, int Index)? TileAt(int column, int row, int top, int sourceTop)
    {
        var y = row - GridTop;
        if (y < 0 || y >= VisibleRows * StrideY)
        {
            return null;
        }

        var source = column >= SourceLeft;
        var x = column - (source ? SourceLeft : Left);
        if (x < 0 || x % StrideX >= 2 * TileWidth || x / StrideX >= PerRow)
        {
            return null;
        }

        var index = (((y / StrideY) + (source ? sourceTop : top)) * PerRow) + (x / StrideX);
        return index < (source ? SourceCount : Count) ? (source, index) : null;
    }

    /// <summary>The buttons of the two button rows, each row from the left with the buttons one column apart.</summary>
    public IEnumerable<(ManagerButton Button, int Column, int Row, string Label)> Buttons()
    {
        foreach (var (buttons, row) in new[] { (_tileButtons, ButtonRow), (_setButtons, SetButtonRow) })
        {
            var column = Left;
            foreach (var (button, label) in buttons)
            {
                yield return (button, column, row, label);
                column += label.Length + 1;
            }
        }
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
            return (column - Left) switch
            {
                >= 0 and < 3 => ManagerButton.PreviousSet,
                >= 4 and < 7 => ManagerButton.NextSet,
                _ => (column - SourceLeft) switch
                {
                    >= 0 and < 3 => ManagerButton.PreviousSource,
                    >= 4 and < 7 => ManagerButton.NextSource,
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
}
