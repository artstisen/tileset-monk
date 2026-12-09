namespace TilesetMonk.Tests;

public sealed class OklchTests
{
    [Theory]
    [InlineData(0x000000u)]
    [InlineData(0xFFFFFFu)]
    [InlineData(0x7F693Eu)]
    [InlineData(0x266636u)]
    [InlineData(0x130C05u)]
    [InlineData(0xFF0000u)]
    [InlineData(0x0000FFu)]
    public void FromOklch_ToOklchOfColor_GivesSameColor(uint color) =>
        Assert.Equal(color, ColorMath.FromOklch(ColorMath.ToOklch(color)));

    [Fact]
    public void ToOklch_Gray_HasNoChroma()
    {
        var gray = ColorMath.ToOklch(0x808080);

        Assert.InRange(gray.C, 0, 1e-4);
        Assert.InRange(gray.L, 0.59, 0.61);
    }

    [Fact]
    public void FromOklch_OutsideScreenColors_KeepsHueAndLightness()
    {
        var wanted = new Oklch(0.7, 0.5, 140);

        var color = ColorMath.ToOklch(ColorMath.FromOklch(wanted));

        Assert.InRange(color.L, 0.68, 0.72);
        Assert.InRange(color.H, 135, 145);
        Assert.True(color.C < 0.5);
    }

    [Fact]
    public void Adjust_SaturationMinus100_MakesGrayOfSameLightness()
    {
        var before = ColorMath.ToOklch(0x266636);

        var after = ColorMath.ToOklch(ColorMath.Adjust(0x266636, saturation: -100));

        Assert.InRange(after.C, 0, 0.002);
        Assert.InRange(after.L, before.L - 0.01, before.L + 0.01);
    }

    [Fact]
    public void Adjust_Gray_StaysGrayWhenSaturationGoesUp() =>
        Assert.InRange(ColorMath.ToOklch(ColorMath.Adjust(0x505050, saturation: 50)).C, 0, 1e-3);

    [Fact]
    public void Adjust_Hue_TurnsHueAndKeepsLightness()
    {
        var before = ColorMath.ToOklch(0x266636);

        var after = ColorMath.ToOklch(ColorMath.Adjust(0x266636, hue: -20));

        Assert.InRange(after.H, before.H - 21, before.H - 19);
        Assert.InRange(after.L, before.L - 0.01, before.L + 0.01);
    }

    [Fact]
    public void Vary_NoSteps_ReturnsColor() => Assert.Equal(0x554A2Fu, ColorMath.Vary(0x554A2F, 0, 0, 0));

    [Fact]
    public void Vary_LighterAndMoreSaturated_GoesThatWay()
    {
        var before = ColorMath.ToOklch(0x554A2F);

        var after = ColorMath.ToOklch(ColorMath.Vary(0x554A2F, 0, 2, 2));

        Assert.True(after.L > before.L + 0.05);
        Assert.True(after.C > before.C);
    }

    [Fact]
    public void Vary_GrayWithMoreSaturation_GetsColor() =>
        Assert.True(ColorMath.ToOklch(ColorMath.Vary(0x505050, 0, 0, 2)).C > 0.01);

    [Fact]
    public void Map_Palette_ChangesEveryColorInPlace()
    {
        var palette = new Palette([0x101010, 0x808080]);

        var mapped = palette.Map(c => c ^ 0xFFFFFF);

        Assert.Equal([0xEFEFEFu, 0x7F7F7Fu], mapped.Colors);
    }
}
