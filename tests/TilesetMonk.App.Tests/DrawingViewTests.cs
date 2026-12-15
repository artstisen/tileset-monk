using AsciiCanvas;

namespace TilesetMonk.App.Tests;

public sealed class DrawingViewTests
{
    // A view from cell (0, 1), 50 x 20 cells of 10 x 20 screen pixels: 500 x 400 pixels.
    private static readonly CellRect _view = new(0, 1, 50, 20);
    private static readonly CellSize _cell = new(10, 20);

    [Fact]
    public void TilePixelAt_Point_GivesTheTilePixelUnderIt()
    {
        var view = new DrawingView(4, ScrollX: 10, ScrollY: 2);

        // 40 pixels right of the view's corner (0, 20) is 10 tile pixels at zoom 4.
        var (x, y) = view.TilePixelAt(40, 28, _view, _cell);

        Assert.Equal(20, x, 6);
        Assert.Equal(4, y, 6);
    }

    [Fact]
    public void CellAt_Point_GivesTheDocumentCell()
    {
        var view = new DrawingView(2);

        Assert.Equal((2, 1), view.CellAt(14, 20 + 12, _view, _cell, 3, 5));
    }

    [Fact]
    public void VisibleCells_View_CoversWhatIsSeen()
    {
        var view = new DrawingView(2, ScrollX: 30, ScrollY: 10);

        // 250 x 200 tile pixels seen from (30, 10): columns 10 to 93, rows 2 to 42.
        var cells = view.VisibleCells(_view, _cell, 3, 5, 120, 41);

        Assert.Equal((10, 2, 84, 39), cells);
    }

    [Fact]
    public void Clamped_PastTheEnd_StopsAtTheLastPartToShow()
    {
        var view = new DrawingView(2, ScrollX: 9999, ScrollY: -5);

        var clamped = view.Clamped(_view, _cell, 360, 205);

        Assert.Equal(360 - 250, clamped.ScrollX);
        Assert.Equal(0, clamped.ScrollY);
    }

    [Fact]
    public void Clamped_SmallDrawing_StaysAtTheCorner() =>
        Assert.Equal(new DrawingView(1), new DrawingView(1, 20, 20).Clamped(_view, _cell, 100, 100));

    [Fact]
    public void ZoomedAround_Point_KeepsTheTilePixelUnderIt()
    {
        var view = new DrawingView(2, 15, 7);
        var before = view.TilePixelAt(123, 87, _view, _cell);

        var zoomed = view.ZoomedAround(5, 123, 87, _view, _cell);

        var after = zoomed.TilePixelAt(123, 87, _view, _cell);
        Assert.Equal(before.X, after.X, 6);
        Assert.Equal(before.Y, after.Y, 6);
        Assert.Equal(5, zoomed.Zoom);
    }

    [Fact]
    public void Fit_Drawing_ShowsAllOfIt()
    {
        var view = DrawingView.Fit(_view, _cell, 360, 205);

        Assert.Equal(500.0 / 360, view.Zoom, 6);
        Assert.Equal((0.0, 0.0), (view.ScrollX, view.ScrollY));
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(49, 19, false)]
    [InlineData(17, 10, true)]
    public void Shows_Cell_IsTrueWhereTheDrawingIs(int column, int row, bool expected) =>
        Assert.Equal(expected, new DrawingView(1).Shows(column, row + 1, _view, _cell, 360, 205));

    [Fact]
    public void DefaultZoom_Cell_IsACellHighForATile() => Assert.Equal(4, DrawingView.DefaultZoom(_cell, 5));
}
