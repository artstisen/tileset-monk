namespace TilesetMonk.Tests;

public sealed class PreprocessingTests
{
    [Fact]
    public void Equals_SameShiftsInNewArrays_AreEqual()
    {
        var a = new Preprocessing(Dark: 5) { Shifts = [new ColorShift(1, 2)] };
        var b = new Preprocessing(Dark: 5) { Shifts = [new ColorShift(1, 2)] };

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, b with { Shifts = [] });
    }

    [Fact]
    public void IsNone_EmptyShifts_IsTrue() => Assert.True(new Preprocessing { Shifts = [] }.IsNone);

    [Theory]
    [InlineData(int.MinValue, 0)]
    [InlineData(0, 101)]
    [InlineData(0, -101)]
    public void IsValid_ToneOrContrastOutOfRange_IsFalse(int dark, int contrast) =>
        Assert.False(new Preprocessing(Dark: dark, Contrast: contrast).IsValid);

    [Fact]
    public void IsValid_UndefinedMode_IsFalse() => Assert.False(new Preprocessing(Mode: (ColorMode)7).IsValid);

    [Fact]
    public void IsValid_LimitsReached_IsTrue() =>
        Assert.True(new Preprocessing(-100, 100, -100, 100, -100, true, ColorMode.BlackWhite, 100).IsValid);
}
