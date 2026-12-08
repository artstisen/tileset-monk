namespace TilesetMonk.App.Tests;

public sealed class ScreenLayoutTests
{
    private static readonly ScreenLayout _layout = new(150, 48, TileCount: 16, ColorCount: 32);

    [Fact]
    public void TileAt_EveryTileCell_FindsThatTile()
    {
        for (var tile = 0; tile < 16; tile++)
        {
            var (column, row) = _layout.TileCell(tile);

            Assert.Equal(tile, _layout.TileAt(column, row));
        }
    }

    [Fact]
    public void TileAt_RowBetweenTileRows_IsNothing()
    {
        var (column, row) = _layout.TileCell(0);

        Assert.Null(_layout.TileAt(column, row + 1));
    }

    [Fact]
    public void SwatchAt_BothCellsOfEverySwatch_FindThatColor()
    {
        for (var color = 0; color < 32; color++)
        {
            var (column, row) = _layout.SwatchCell(color);

            Assert.Equal(color, _layout.SwatchAt(column, row));
            Assert.Equal(color, _layout.SwatchAt(column + 1, row));
        }
    }

    [Fact]
    public void SwatchAt_PastLastColor_IsNothing()
    {
        var (column, row) = _layout.SwatchCell(31);

        Assert.Null(_layout.SwatchAt(column + 2, row));
    }

    [Fact]
    public void View_DefaultSize_EndsBeforePanel()
    {
        Assert.True(_layout.View.Right < _layout.Panel.X);
        Assert.Equal(_layout.Columns, _layout.Panel.Right);
    }

    [Fact]
    public void Editor_PixelAt_MapsBlocksToPixels()
    {
        var grid = _layout.Editor(3, 5);

        Assert.Equal(2 * grid.BlockHeight, grid.BlockWidth);
        Assert.Equal((0, 0), grid.PixelAt(grid.Left, grid.Top));
        Assert.Equal((2, 4), grid.PixelAt(grid.Right - 1, grid.Bottom - 1));
        Assert.Null(grid.PixelAt(grid.Right, grid.Top));
    }
}
