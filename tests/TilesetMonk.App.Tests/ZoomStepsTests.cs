namespace TilesetMonk.App.Tests;

public sealed class ZoomStepsTests
{
    [Theory]
    [InlineData(14, true, 16)]
    [InlineData(14, false, 13)]
    [InlineData(15, true, 16)]
    [InlineData(15, false, 14)]
    public void Next_FromSize_GoesToNeighbouringStep(double current, bool zoomIn, double expected) =>
        Assert.Equal(expected, ZoomSteps.Next(current, zoomIn));

    [Theory]
    [InlineData(ZoomSteps.Largest, true)]
    [InlineData(ZoomSteps.Smallest, false)]
    public void Next_AtEnd_StaysThere(double current, bool zoomIn) => Assert.Equal(current, ZoomSteps.Next(current, zoomIn));
}
