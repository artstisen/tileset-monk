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

    [Fact]
    public void Shade_EveryOffset_DiffersAndStaysNearTheColor()
    {
        foreach (var offset in (double[])[0.1, 0.2, 0.5, 0.9, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10])
        {
            // Every 17th step of each channel, so black, white, grays and full colors are all tried.
            for (var i = 0; i < 16 * 16 * 16; i++)
            {
                var color = (uint)((((i >> 8) * 17) << 16) | (((i >> 4) & 15) * 17 << 8) | ((i & 15) * 17));

                var shade = ColorMath.Shade(color, offset);

                Assert.NotEqual(color, shade);
                Assert.InRange(Math.Abs(ColorMath.ToOklch(shade).L - ColorMath.ToOklch(color).L), 0, 0.27);
            }
        }
    }

    [Theory]
    [InlineData(0x000000u)]
    [InlineData(0x060709u)]
    [InlineData(0x2B3F6Bu)]
    [InlineData(0xC08040u)]
    [InlineData(0xFFFFFFu)]
    public void Shade_SmallestOffset_IsOnlyAFewLevelsAway(uint color)
    {
        var shade = ColorMath.Shade(color, ColorMath.MinShadeOffset);

        foreach (var shift in (int[])[0, 8, 16])
        {
            Assert.InRange(Math.Abs((int)((shade >> shift) & 0xFF) - (int)((color >> shift) & 0xFF)), 0, 3);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10.1)]
    [InlineData(double.NaN)]
    public void Shade_OffsetOutOfRange_Throws(double offset) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ColorMath.Shade(0x808080, offset));
}
