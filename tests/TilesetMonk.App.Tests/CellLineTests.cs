namespace TilesetMonk.App.Tests;

public sealed class CellLineTests
{
    [Theory]
    [InlineData(0, 0, 5, 0)]
    [InlineData(0, 0, 4, 2)]
    [InlineData(3, 3, 0, 0)]
    public void Between_TwoCells_IsConnectedAndEndsAtTarget(int x0, int y0, int x1, int y1)
    {
        var cells = CellLine.Between((x0, y0), (x1, y1)).ToList();

        Assert.Equal((x1, y1), cells[^1]);
        var previous = (x0, y0);
        foreach (var cell in cells)
        {
            Assert.InRange(Math.Abs(cell.X - previous.Item1), 0, 1);
            Assert.InRange(Math.Abs(cell.Y - previous.Item2), 0, 1);
            previous = cell;
        }
    }
}
