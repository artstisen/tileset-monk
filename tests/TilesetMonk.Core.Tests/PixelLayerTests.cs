namespace TilesetMonk.Tests;

public sealed class PixelLayerTests
{
    // 4 x 3 cells of 3 x 5 pixels: 12 x 15 pixels.
    private static readonly PixelLayer _empty = new(4, 3, 3, 5);

    [Fact]
    public void Constructor_NewLayer_IsTransparent()
    {
        Assert.Equal((12, 15), (_empty.Width, _empty.Height));
        Assert.True(_empty.IsEmpty);
        Assert.Null(_empty[0, 0]);
        Assert.Empty(_empty.Runs());
    }

    [Fact]
    public void With_Pixels_SetsThemInACopy()
    {
        var layer = _empty.With([(0, 0, 0x000000u), (11, 14, 0xFF8040u)]);

        Assert.Equal(0x000000u, layer[0, 0]);
        Assert.Equal(0xFF8040u, layer[11, 14]);
        Assert.Null(layer[1, 0]);
        Assert.True(_empty.IsEmpty);
    }

    [Fact]
    public void With_PixelsOutside_LeavesThemOut() =>
        Assert.Same(_empty, _empty.With([(-1, 0, 1u), (12, 0, 1u), (0, 15, 1u)]));

    [Fact]
    public void With_NothingChanged_IsTheSameLayer()
    {
        var layer = _empty.With([(4, 4, 0x112233u)]);

        Assert.Same(layer, layer.With([(4, 4, 0x112233u), (5, 5, null)]));
    }

    [Fact]
    public void With_LastPixelErased_IsEmptyAgain()
    {
        var layer = _empty.With([(7, 7, 5u)]).With([(7, 7, null)]);

        Assert.True(layer.IsEmpty);
    }

    [Fact]
    public void Runs_PixelsAcrossCells_JoinsNeighboursOfOneColor()
    {
        var layer = _empty.With([(2, 6, 1u), (3, 6, 1u), (4, 6, 2u), (11, 6, 2u), (0, 14, 1u)]);

        Assert.Equal([new PixelRun(2, 6, 2, 1), new PixelRun(4, 6, 1, 2), new PixelRun(11, 6, 1, 2), new PixelRun(0, 14, 1, 1)], layer.Runs());
    }

    [Fact]
    public void Resized_OtherGridAndTileSize_KeepsPlacesAndCutsOffTheRest()
    {
        var layer = _empty.With([(0, 0, 1u), (7, 9, 2u), (11, 14, 3u)]);

        var resized = layer.Resized(2, 2, 4, 6);

        Assert.Equal((8, 12), (resized.Width, resized.Height));
        Assert.Equal([new PixelRun(0, 0, 1, 1), new PixelRun(7, 9, 1, 2)], resized.Runs());
        Assert.Same(layer, layer.Resized(4, 3, 3, 5));
    }

    [Fact]
    public void FromRuns_RunsAcrossCellsAndEdges_AreWhatWithGives()
    {
        PixelRun[] runs = [new(-2, 0, 5, 0xFF0000), new(2, 3, 9, 0x00FF00), new(10, 7, 50, 0x0000FF), new(0, 99, 3, 0x123456), new(3, 3, 2, 0x111111)];

        var layer = PixelLayer.FromRuns(4, 2, 3, 5, runs);

        var expected = new PixelLayer(4, 2, 3, 5).With(
            runs.SelectMany(run => Enumerable.Range(run.X, run.Length).Select(x => (x, run.Y, (uint?)run.Color))));
        Assert.Equal(expected.Runs(), layer.Runs());
        Assert.False(layer.IsEmpty);
    }
}
