using AsciiCanvas;

namespace TilesetMonk.App.Tests;

public sealed class TilesetManagerLayoutTests
{
    // A view of 120 x 40 cells, tiles of 3 x 5 pixels: 6 columns and 5 rows a tile, 8 columns and 6 rows from one to the next.
    private static readonly TilesetManagerLayout _layout = new(new CellRect(0, 1, 120, 40), 3, 5, Count: 24, 3, 5, SourceCount: 40);

    [Fact]
    public void PerRow_DefaultView_FillsHalfTheWidth() =>
        Assert.Equal(7, _layout.PerRow(source: false));

    [Fact]
    public void VisibleRows_DefaultView_EndAboveTheButtons() =>
        Assert.True(_layout.GridTop + (_layout.VisibleRows(source: false) * _layout.StrideY(source: false)) < _layout.FirstButtonRow);

    [Fact]
    public void SourceLeft_DefaultView_IsRightOfTheLastTileShown() =>
        Assert.True(_layout.SourceLeft > _layout.Left + ((_layout.PerRow(source: false) - 1) * _layout.StrideX(source: false)) + 6);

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
    }

    [Fact]
    public void TileCell_RowScrolledAway_IsNull() =>
        Assert.Null(_layout.TileCell(source: true, 0, top: 1));

    [Fact]
    public void TileAt_PastTheLastTile_IsNull()
    {
        var last = _layout.TileCell(source: false, 23, top: 0)!.Value;

        Assert.Null(_layout.TileAt(last.Column + _layout.StrideX(source: false), last.Row, top: 0, sourceTop: 0));
    }

    [Fact]
    public void MaxTop_TilesThatFit_IsZero() =>
        Assert.Equal(0, _layout.MaxTop(source: false));

    [Fact]
    public void MaxTop_MoreTilesThanFit_ScrollsToTheLastRow()
    {
        var many = _layout with { SourceCount = 200 };

        Assert.True(many.MaxTop(source: true) > 0);
    }

    [Fact]
    public void ButtonAt_EachButton_FindsIt()
    {
        foreach (var (button, column, row, label) in _layout.Buttons())
        {
            Assert.Equal(button, _layout.ButtonAt(column, row));
            Assert.Equal(button, _layout.ButtonAt(column + label.Length - 1, row));
        }
    }

    [Fact]
    public void Buttons_EveryTileAndTilesetButton_IsThere() =>
        Assert.Equal(Enum.GetValues<ManagerButton>().Length - 5, _layout.Buttons().Count());

    [Fact]
    public void ButtonAt_DoneAndTheArrows_FindsThem()
    {
        Assert.Equal(ManagerButton.Done, _layout.ButtonAt(_layout.DoneColumn, _layout.TitleRow));
        Assert.Equal(ManagerButton.PreviousSet, _layout.ButtonAt(_layout.Left, _layout.HeadingRow));
        Assert.Equal(ManagerButton.NextSet, _layout.ButtonAt(_layout.Left + 4, _layout.HeadingRow));
        Assert.Equal(ManagerButton.PreviousSource, _layout.ButtonAt(_layout.SourceLeft, _layout.HeadingRow));
        Assert.Equal(ManagerButton.NextSource, _layout.ButtonAt(_layout.SourceLeft + 6, _layout.HeadingRow));
    }

    [Fact]
    public void ButtonAt_BetweenTheArrows_IsNull() =>
        Assert.Null(_layout.ButtonAt(_layout.Left + 3, _layout.HeadingRow));

    [Theory]
    [InlineData(120)]
    [InlineData(60)]
    [InlineData(25)]
    public void Buttons_AnyWidth_StayInsideTheView(int width)
    {
        var layout = _layout with { View = new CellRect(0, 1, width, 40) };

        Assert.All(layout.Buttons(), button => Assert.True(button.Column + button.Label.Length <= width));
    }

    [Fact]
    public void Buttons_NarrowView_WrapOntoMoreRowsAboveTheHint()
    {
        var layout = _layout with { View = new CellRect(0, 1, 60, 40) };

        var rows = layout.Buttons().Select(button => button.Row).Distinct().ToList();

        Assert.True(rows.Count > 2);
        Assert.Equal(layout.HintRow - 1, rows.Max());
        Assert.Equal(layout.FirstButtonRow, rows.Min());
    }

    [Fact]
    public void VisibleRows_ViewTooShort_IsZeroSoTilesNeverCoverTheButtons()
    {
        var layout = _layout with { View = new CellRect(0, 1, 120, 12) };

        Assert.Equal(0, layout.VisibleRows(source: false));
        Assert.Null(layout.TileCell(source: false, 0, top: 0));
    }

    [Fact]
    public void TileAt_SourceWithLargerTiles_UsesTheSourceTileSize()
    {
        var layout = _layout with { SourceTileWidth = 8, SourceTileHeight = 8 };
        var (column, row) = layout.TileCell(source: true, 1, top: 0)!.Value;

        Assert.Equal(layout.SourceLeft + 18, column);
        Assert.Equal((true, 1), layout.TileAt(column + 15, row + 7, top: 0, sourceTop: 0));
        Assert.Null(layout.TileAt(column + 16, row, top: 0, sourceTop: 0));
    }
}
