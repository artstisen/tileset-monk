namespace TilesetMonk.Tests;

public sealed class ColorShiftTests
{
    [Theory]
    [InlineData(0x1000000u, 0u, 20)]
    [InlineData(0u, 0x1000000u, 20)]
    [InlineData(0u, 0u, 0)]
    [InlineData(0u, 0u, 101)]
    public void IsValid_ColorOrRangeOutOfRange_IsFalse(uint from, uint to, int range) =>
        Assert.False(new ColorShift(from, to, range).IsValid);

    [Fact]
    public void IsValid_NewChange_IsTrue() => Assert.True(new ColorShift(0x8A6A5A, 0x4060A0).IsValid);

    [Fact]
    public void Radius_WiderRange_ReachesFarther() =>
        Assert.True(new ColorShift(0, 0, 80).Radius > new ColorShift(0, 0).Radius);
}
