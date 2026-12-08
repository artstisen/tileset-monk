namespace TilesetMonk.Tests;

public sealed class PaletteFitterTests
{
    [Fact]
    public void Fit_FewerColorsThanAsked_ReturnsThoseColorsDarkestFirst()
    {
        uint[] pixels = [0xFFFFFF, 0x000000, 0xFF0000, 0x000000, 0xFF0000];

        var palette = PaletteFitter.Fit(pixels, 16);

        Assert.Equal([0x000000u, 0xFF0000u, 0xFFFFFFu], palette.Colors);
    }

    [Fact]
    public void Fit_ManyColors_ReturnsAtMostAskedAndIsDeterministic()
    {
        var pixels = Enumerable.Range(0, 4096).Select(i => (uint)(i * 4099) & 0xFFFFFF).ToArray();

        var first = PaletteFitter.Fit(pixels, 12);
        var second = PaletteFitter.Fit(pixels, 12);

        Assert.InRange(first.Count, 2, 12);
        Assert.Equal(first.Colors, second.Colors);
    }

    [Fact]
    public void Fit_TwoClusters_FindsBothClusters()
    {
        var pixels = Enumerable.Range(0, 200).Select(i => i % 2 == 0 ? 0x200000u + (uint)(i % 7) : 0x00E000u + (uint)(i % 5)).ToArray();

        var palette = PaletteFitter.Fit(pixels, 2);

        Assert.Equal(2, palette.Count);
        Assert.InRange(ColorMath.Distance(palette[0], 0x200003), 0, 200);
        Assert.InRange(ColorMath.Distance(palette[1], 0x00E002), 0, 200);
    }
}
