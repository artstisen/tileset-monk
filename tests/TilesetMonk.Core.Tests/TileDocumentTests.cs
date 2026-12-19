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

    [Fact]
    public void Clone_WithPixels_KeepsTheLayer()
    {
        var document = TestData.SampleDocument();
        document.Pixels = document.Pixels.With([(1, 1, 0xFF0000u)]);
        document.PixelsVisible = false;

        var clone = document.Clone();

        Assert.Same(document.Pixels, clone.Pixels);
        Assert.False(clone.PixelsVisible);
    }

    [Fact]
    public void Pixels_LayerOfAnotherSize_Throws()
    {
        var document = TestData.SampleDocument();

        Assert.Throws<ArgumentException>(() => document.Pixels = new PixelLayer(document.Columns + 1, document.Rows, 3, 5));
    }
}
