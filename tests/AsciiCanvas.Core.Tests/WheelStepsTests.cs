namespace AsciiCanvas.Tests;

public sealed class WheelStepsTests
{
    [Fact]
    public void Add_WholeNotches_AreGivenAtOnce()
    {
        var wheel = new WheelSteps();

        Assert.Equal(1, wheel.Add(1));
        Assert.Equal(-2, wheel.Add(-2));
    }

    [Fact]
    public void Add_FractionsOfATouchpad_AddUpToNotches()
    {
        var wheel = new WheelSteps();

        Assert.Equal(3, Enumerable.Range(0, 30).Sum(_ => wheel.Add(0.1)));
    }

    [Fact]
    public void Add_OtherDirection_StartsAgain()
    {
        var wheel = new WheelSteps();
        wheel.Add(0.9);

        Assert.Equal(0, wheel.Add(-0.5));
        Assert.Equal(-1, wheel.Add(-0.5));
    }
}
