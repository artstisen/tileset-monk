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
}
