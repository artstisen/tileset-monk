namespace TilesetMonk.Tests;

public sealed class PreprocessorTests
{
    [Fact]
    public void Apply_NoChanges_ReturnsSamplesAsTheyAre()
    {
        uint[] samples = [0x102030, 0x808080, 0xF0E0D0];

        var result = Preprocessor.Apply(samples, 3, 1, default);

        Assert.Equal(samples, result);
    }

    [Theory]
    [InlineData(100, 100, 100)]
    [InlineData(-100, -100, -100)]
    [InlineData(100, -100, 100)]
    public void Tone_BlackAndWhite_StayWhereTheyAre(int dark, int mid, int bright)
    {
        var settings = new Preprocessing(dark, mid, bright);

        Assert.Equal(0, Preprocessor.Tone(0, settings), 6);
        Assert.Equal(1, Preprocessor.Tone(1, settings), 6);
    }

    [Fact]
    public void Tone_DarkLightened_ChangesDarkTonesMoreThanBrightOnes()
    {
        var settings = new Preprocessing(Dark: 100);

        var darkChange = Preprocessor.Tone(1.0 / 3, settings) - (1.0 / 3);
        var brightChange = Preprocessor.Tone(0.9, settings) - 0.9;

        Assert.Equal(0.2, darkChange, 3);
        Assert.InRange(brightChange, 0, 0.02);
    }

    [Fact]
    public void Tone_BrightDarkened_DarkensBrightTones() =>
        Assert.True(Preprocessor.Tone(2.0 / 3, new Preprocessing(Bright: -50)) < 2.0 / 3);

    [Theory]
    [InlineData(-100, 100, -100)]
    [InlineData(100, -100, 100)]
    [InlineData(-100, -100, 0)]
    public void Tone_StrongOppositeChanges_NeverGoesDown(int dark, int mid, int bright)
    {
        var settings = new Preprocessing(dark, mid, bright);
        var previous = 0.0;

        for (var i = 0; i <= 200; i++)
        {
            var tone = Preprocessor.Tone(i / 200.0, settings);
            Assert.True(tone >= previous - 1e-12, $"Tone at {i / 200.0} is {tone}, below {previous}.");
            previous = tone;
        }
    }

    [Fact]
    public void Apply_Sharpen_PushesAnEdgeApart()
    {
        uint[] samples = [0x404040, 0x404040, 0xC0C0C0, 0xC0C0C0];

        var result = Preprocessor.Apply(samples, 4, 1, new Preprocessing(Sharpen: 100));

        Assert.True(ColorMath.ToOklch(result[1]).L < ColorMath.ToOklch(samples[1]).L);
        Assert.True(ColorMath.ToOklch(result[2]).L > ColorMath.ToOklch(samples[2]).L);
    }

    [Fact]
    public void Apply_SharpenFlatArea_LeavesIt()
    {
        var samples = Enumerable.Repeat(0x6A8F3Cu, 9).ToArray();

        var result = Preprocessor.Apply(samples, 3, 3, new Preprocessing(Sharpen: 100));

        Assert.All(result, color => Assert.True(ColorMath.Distance(color, 0x6A8F3C) <= 9, ColorMath.ToHex(color)));
    }

    [Fact]
    public void Apply_ToneChange_KeepsHue()
    {
        uint[] samples = [0xA03020];

        var result = Preprocessor.Apply(samples, 1, 1, new Preprocessing(Mid: 60));

        var before = ColorMath.ToOklch(samples[0]);
        var after = ColorMath.ToOklch(result[0]);
        Assert.True(after.L > before.L);
        Assert.Equal(before.H, after.H, 0);
    }

    [Fact]
    public void Apply_SaturationDown100_MakesGray()
    {
        uint[] samples = [0xA03020, 0x2050C0];

        var result = Preprocessor.Apply(samples, 2, 1, new Preprocessing(Saturation: -100));

        Assert.All(result, color => Assert.True(ColorMath.ToOklch(color).C < 0.001, ColorMath.ToHex(color)));
    }

    [Fact]
    public void Apply_SaturationUp_SaturatesAndKeepsHueAndLightness()
    {
        uint[] samples = [0x8A6A5A];

        var result = Preprocessor.Apply(samples, 1, 1, new Preprocessing(Saturation: 50));

        var before = ColorMath.ToOklch(samples[0]);
        var after = ColorMath.ToOklch(result[0]);
        Assert.Equal(before.C * 1.5, after.C, 2);
        Assert.InRange(after.H, before.H - 1.5, before.H + 1.5);
        Assert.Equal(before.L, after.L, 2);
    }

    [Fact]
    public void Apply_Invert_MakesANegative()
    {
        uint[] samples = [0x000000, 0xFFFFFF, 0x2050C0];

        var result = Preprocessor.Apply(samples, 3, 1, new Preprocessing(Invert: true));

        Assert.Equal([0xFFFFFFu, 0x000000u, 0xDFAF3Fu], result);
    }

    [Fact]
    public void Apply_Gray_RemovesSaturationAndKeepsLightness()
    {
        uint[] samples = [0xA03020];

        var result = Preprocessor.Apply(samples, 1, 1, new Preprocessing(Saturation: 80, Mode: ColorMode.Gray));

        Assert.True(ColorMath.ToOklch(result[0]).C < 0.001);
        Assert.Equal(ColorMath.ToOklch(samples[0]).L, ColorMath.ToOklch(result[0]).L, 2);
    }

    [Fact]
    public void Apply_BlackWhite_SplitsAtMiddleLightness()
    {
        uint[] samples = [0x303030, 0x606060, 0xA0A0A0, 0xE04020];

        var result = Preprocessor.Apply(samples, 4, 1, new Preprocessing(Mode: ColorMode.BlackWhite));

        Assert.Equal([0x000000u, 0x000000u, 0xFFFFFFu, 0xFFFFFFu], result);
    }

    [Fact]
    public void Apply_BlackWhiteMidRaised_MakesMoreWhite()
    {
        uint[] samples = [0x606060];

        var result = Preprocessor.Apply(samples, 1, 1, new Preprocessing(Mid: 100, Mode: ColorMode.BlackWhite));

        Assert.Equal(0xFFFFFFu, result[0]);
    }

    [Fact]
    public void Apply_ColorShift_MovesTheColorAndNearOnesButNotFarOnes()
    {
        uint[] samples = [0x8A6A5A, 0x8E6E5C, 0x2050C0];
        var settings = new Preprocessing { Shifts = [new ColorShift(0x8A6A5A, 0x4060A0)] };

        var result = Preprocessor.Apply(samples, 3, 1, settings);

        Assert.True(ColorMath.Distance(result[0], 0x4060A0) <= 12, ColorMath.ToHex(result[0]));
        Assert.True(ColorMath.Distance(result[1], 0x4060A0) < ColorMath.Distance(samples[1], 0x4060A0), ColorMath.ToHex(result[1]));
        Assert.Equal(samples[2], result[2]);
    }

    [Fact]
    public void Apply_ColorShiftThenInvert_ShiftsTheOriginalColor()
    {
        uint[] samples = [0x8A6A5A];
        var settings = new Preprocessing(Invert: true) { Shifts = [new ColorShift(0x8A6A5A, 0x000000)] };

        var result = Preprocessor.Apply(samples, 1, 1, settings);

        Assert.True(ColorMath.Distance(result[0], 0xFFFFFF) <= 12, ColorMath.ToHex(result[0]));
    }

    [Fact]
    public void Equals_SameShiftsInNewArrays_AreEqual()
    {
        var a = new Preprocessing(Dark: 5) { Shifts = [new ColorShift(1, 2)] };
        var b = new Preprocessing(Dark: 5) { Shifts = [new ColorShift(1, 2)] };

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, b with { Shifts = [] });
        Assert.True(new Preprocessing { Shifts = [] }.IsNone);
    }

    [Fact]
    public void Apply_Contrast_SpreadsLightnessFromTheAverage()
    {
        uint[] samples = [0x404040, 0xC0C0C0];
        var before = ColorMath.ToOklch(samples[1]).L - ColorMath.ToOklch(samples[0]).L;

        var result = Preprocessor.Apply(samples, 2, 1, new Preprocessing(Contrast: 50));

        var after = ColorMath.ToOklch(result[1]).L - ColorMath.ToOklch(result[0]).L;
        Assert.InRange(after, (before * 1.5) - 0.01, (before * 1.5) + 0.01);
    }

    [Fact]
    public void Apply_ContrastDown100_GivesEverySampleTheAverageLightness()
    {
        uint[] samples = [0x202020, 0xE0E0E0];

        var result = Preprocessor.Apply(samples, 2, 1, new Preprocessing(Contrast: -100));

        Assert.Equal(result[0], result[1]);
    }

    [Fact]
    public void Apply_TooManyShifts_Throws()
    {
        var settings = new Preprocessing { Shifts = [.. Enumerable.Range(0, Preprocessing.MaxShifts + 1).Select(i => new ColorShift((uint)i, 0))] };

        Assert.Throws<ArgumentOutOfRangeException>(() => Preprocessor.Apply([0], 1, 1, settings));
    }

    [Theory]
    [InlineData(101, 0, 0, 0, 0)]
    [InlineData(0, 0, -101, 0, 0)]
    [InlineData(0, 0, 0, -1, 0)]
    [InlineData(0, 0, 0, 101, 0)]
    [InlineData(0, 0, 0, 0, -101)]
    [InlineData(0, 0, 0, 0, 0, 101)]
    public void Apply_ValueOutOfRange_Throws(int dark, int mid, int bright, int sharpen, int saturation, int contrast = 0) =>
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Preprocessor.Apply([0], 1, 1, new Preprocessing(dark, mid, bright, sharpen, saturation, Contrast: contrast)));
}
