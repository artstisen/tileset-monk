namespace TilesetMonk.Tests;

public sealed class TileDocumentTests
{
    [Fact]
    public void Clone_ThenChangeCell_LeavesOriginal()
    {
        var document = TestData.SampleDocument();

        var copy = document.Clone();
        copy[0, 0] = new TileCell(7, 3, 3);

        Assert.Equal(new TileCell(0, 1, 0), document[0, 0]);
        Assert.Equal(new TileCell(7, 3, 3), copy[0, 0]);
    }
}
