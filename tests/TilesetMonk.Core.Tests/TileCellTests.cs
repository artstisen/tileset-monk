namespace TilesetMonk.Tests;

public sealed class TileCellTests
{
    private static readonly Palette _palette = TestData.FourColors();

    [Fact]
    public void WithVisibleShape_ShapeInOneColor_GetsNextColor()
    {
        var cell = new TileCell(0, 2, 2);

        Assert.Equal(new TileCell(0, 3, 2), cell.WithVisibleShape(TileMask.Parse("#.", ".#"), _palette));
    }

    [Theory]
    [InlineData("..", "..")]
    [InlineData("##", "##")]
    public void WithVisibleShape_EmptyOrFullTile_StaysAsItIs(string row1, string row2)
    {
        var cell = new TileCell(0, 2, 2);

        Assert.Equal(cell, cell.WithVisibleShape(TileMask.Parse(row1, row2), _palette));
    }

    [Fact]
    public void WithVisibleShape_TwoColors_StaysAsItIs()
    {
        var cell = new TileCell(0, 1, 2);

        Assert.Equal(cell, cell.WithVisibleShape(TileMask.Parse("#.", ".#"), _palette));
    }
}
