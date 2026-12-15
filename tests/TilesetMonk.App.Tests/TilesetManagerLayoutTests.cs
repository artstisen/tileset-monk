using AsciiCanvas;

namespace TilesetMonk.App.Tests;

public sealed class TilesetManagerLayoutTests
{
    // A view of 120 x 40 cells, tiles of 3 x 5 pixels: 6 columns and 5 rows a tile, 8 columns and 6 rows from one to the next.
    private static readonly TilesetManagerLayout _layout = new(new CellRect(0, 1, 120, 40), 3, 5, Count: 24, SourceCount: 40);

    [Fact]
    public void PerRowAndVisibleRows_View_FillHalfTheWidthAndTheHeightAboveTheButtons()
    {
        Assert.Equal(7, _layout.PerRow);
        Assert.True(_layout.GridTop + (_layout.VisibleRows * _layout.StrideY) < _layout.ButtonRow);
        Assert.True(_layout.SourceLeft > _layout.Left + ((_layout.PerRow - 1) * _layout.StrideX) + 6);
    }

    [Fact]
    public void TileAt_EveryCellOfATile_FindsIt()
    {
        var (column, row) = _layout.TileCell(source: false, 9, top: 0)!.Value;

        for (var y = 0; y < 5; y++)
        {
            for (var x = 0; x < 6; x++)
            {
                Assert.Equal((false, 9), _layout.TileAt(column + x, row + y, top: 0, sourceTop: 0));
            }
        }

        Assert.Null(_layout.TileAt(column + 6, row, top: 0, sourceTop: 0));
    }

    [Fact]
    public void TileAt_SourceGridScrolled_CountsTheRowsScrolled()
    {
        var (column, row) = _layout.TileCell(source: true, 15, top: 1)!.Value;

        Assert.Equal((true, 15), _layout.TileAt(column, row, top: 0, sourceTop: 1));
        Assert.Null(_layout.TileCell(source: true, 0, top: 1));
    }

    [Fact]
    public void TileAt_PastTheLastTile_IsNull()
    {
        var last = _layout.TileCell(source: false, 23, top: 0)!.Value;

        Assert.Null(_layout.TileAt(last.Column + _layout.StrideX, last.Row, top: 0, sourceTop: 0));
    }

    [Fact]
    public void MaxTop_TilesThatFit_IsZero()
    {
        Assert.Equal(0, _layout.MaxTop(24));
        Assert.True(_layout.MaxTop(200) > 0);
    }

    [Fact]
    public void ButtonAt_EachButton_FindsIt()
    {
        foreach (var (button, column, row, label) in _layout.Buttons())
        {
            Assert.Equal(button, _layout.ButtonAt(column, row));
            Assert.Equal(button, _layout.ButtonAt(column + label.Length - 1, row));
        }

        Assert.Equal(Enum.GetValues<ManagerButton>().Length - 5, _layout.Buttons().Count());

        Assert.Equal(ManagerButton.Done, _layout.ButtonAt(_layout.DoneColumn, _layout.TitleRow));
        Assert.Equal(ManagerButton.PreviousSet, _layout.ButtonAt(_layout.Left, _layout.HeadingRow));
        Assert.Equal(ManagerButton.NextSet, _layout.ButtonAt(_layout.Left + 4, _layout.HeadingRow));
        Assert.Equal(ManagerButton.PreviousSource, _layout.ButtonAt(_layout.SourceLeft, _layout.HeadingRow));
        Assert.Equal(ManagerButton.NextSource, _layout.ButtonAt(_layout.SourceLeft + 6, _layout.HeadingRow));
        Assert.Null(_layout.ButtonAt(_layout.Left + 3, _layout.HeadingRow));
    }

    [Fact]
    public void Buttons_DefaultView_EndBeforeTheViewEnds()
    {
        Assert.All(_layout.Buttons(), button => Assert.True(button.Column + button.Label.Length <= _layout.View.X + _layout.View.Width));
    }
}
