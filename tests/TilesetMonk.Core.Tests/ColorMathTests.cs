namespace TilesetMonk.Tests;

public sealed class ColorMathTests
{
    [Theory]
    [InlineData("#c08040", true, 0xC08040u)]
    [InlineData("C08040", true, 0xC08040u)]
    [InlineData("#c0804", false, 0u)]
    [InlineData("#gg8040", false, 0u)]
    public void TryParseHex_Text_ParsesColors(string text, bool ok, uint expected)
    {
        var result = ColorMath.TryParseHex(text, out var color);

        Assert.Equal(ok, result);
        Assert.Equal(expected, color);
    }

    [Theory]
    [InlineData(100, 0)]
    [InlineData(-100, 0)]
    [InlineData(0, 100)]
    public void AdjustTone_NoContrastMiddleShift_KeepsHue(int brightness, int contrast)
    {
        var before = ColorMath.ToOklch(0x8A6A5A);

        var after = ColorMath.ToOklch(ColorMath.AdjustTone(0x8A6A5A, brightness, contrast, 0.5));

        Assert.InRange(after.H, before.H - 2, before.H + 2);
        Assert.NotEqual(before.L, after.L, 3);
    }

    [Fact]
    public void AdjustTone_ContrastDown100_GivesTheMiddleLightness() =>
        Assert.Equal(0.6, ColorMath.ToOklch(ColorMath.AdjustTone(0x202020, 0, -100, 0.6)).L, 2);

    [Fact]
    public void AdjustTone_Nothing_KeepsTheColor() => Assert.Equal(0x8A6A5Au, ColorMath.AdjustTone(0x8A6A5A, 0, 0, 0.5));

    [Theory]
    [InlineData(0x000000u, true)]
    [InlineData(0x101010u, true)]
    [InlineData(0x2B3F6Bu, true)]
    [InlineData(0xC08040u, true)]
    [InlineData(0xF0F0E8u, false)]
    [InlineData(0xFFFFFFu, false)]
    public void Shade_AnyColor_IsALittleLighterOrDarkerOnWhite(uint color, bool lighter)
    {
        var before = ColorMath.ToOklch(color).L;

        var after = ColorMath.ToOklch(ColorMath.Shade(color)).L;

        Assert.Equal(lighter, after > before);
        Assert.InRange(Math.Abs(after - before), 0.03, 0.2);
    }
}
