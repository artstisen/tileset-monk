namespace TilesetMonk.App.Tests;

public sealed class ParsedCommandTests
{
    [Fact]
    public void Parse_Words_GivesLowerCaseNameAndArguments()
    {
        var parsed = ParsedCommand.Parse("  GRID 160   54 ");

        Assert.Equal("grid", parsed.Name);
        Assert.Equal(["160", "54"], parsed.Arguments);
    }

    [Fact]
    public void Parse_EmptyLine_HasNoName()
    {
        var parsed = ParsedCommand.Parse("   ");

        Assert.Equal(string.Empty, parsed.Name);
        Assert.Equal(0, parsed.Count);
    }

    [Fact]
    public void Text_UnquotedPathWithSpaces_KeepsItAsTyped()
    {
        var parsed = ParsedCommand.Parse(@"open C:\my pictures\city  map.png");

        Assert.Equal(@"C:\my pictures\city  map.png", parsed.Text(0));
    }

    [Fact]
    public void Text_QuotedPath_RemovesQuotes()
    {
        var parsed = ParsedCommand.Parse("open \"/home/anna/my pictures/city.png\"");

        Assert.Equal("/home/anna/my pictures/city.png", parsed.Text(0));
    }

    [Fact]
    public void FirstSetting_ExportWithSpacesInName_EndsNameAtFirstSetting()
    {
        var parsed = ParsedCommand.Parse("export my tiles.png style=gap scale=4");

        var first = parsed.FirstSetting(1);

        Assert.Equal(2, first);
        Assert.Equal("my tiles.png", parsed.Text(0, first));
        Assert.Equal(["style=gap", "scale=4"], parsed.Arguments.Skip(first));
    }

    [Fact]
    public void FirstSetting_QuotedNameWithEqualsSign_IsNotASetting()
    {
        var parsed = ParsedCommand.Parse("export \"a=b.svg\" style=rounded");

        Assert.Equal(1, parsed.FirstSetting(1));
        Assert.Equal("a=b.svg", parsed.Text(0, 1));
    }

    [Theory]
    [InlineData("0.2")]
    [InlineData("0,2")]
    public void TryParseDecimal_PointOrComma_ReadsSameNumber(string text)
    {
        var ok = ParsedCommand.TryParseDecimal(text, out var value);

        Assert.True(ok);
        Assert.Equal(0.2, value, 10);
    }

    [Fact]
    public void TryParseDecimal_NotANumber_IsFalse() => Assert.False(ParsedCommand.TryParseDecimal("thin", out _));

    [Fact]
    public void ExpandPath_Tilde_StartsAtHomeFolder()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var path = ParsedCommand.ExpandPath("~/pictures/city.png");

        Assert.Equal(Path.GetFullPath(Path.Combine(home, "pictures/city.png")), path);
    }

    [Fact]
    public void Parse_QuoteNotClosed_KeepsTheWord()
    {
        var parsed = ParsedCommand.Parse("open \"my picture.png");

        Assert.Equal("my picture.png", parsed.Text(0));
    }

    [Theory]
    [InlineData("1280x640", 1280, 640)]
    [InlineData("1X32768", 1, 32768)]
    public void ParseSize_Size_IsRead(string text, int width, int height) => Assert.Equal((width, height), ParsedCommand.ParseSize(text));

    [Theory]
    [InlineData("0x5")]
    [InlineData("5")]
    [InlineData("1x2x3")]
    [InlineData("1x32769")]
    [InlineData("-1x5")]
    public void ParseSize_NoSize_Throws(string text) => Assert.Throws<FormatException>(() => ParsedCommand.ParseSize(text));

    [Fact]
    public void ParseCorner_Corner_MayBeBeforeTheDrawing() => Assert.Equal((-3, 7), ParsedCommand.ParseCorner("-3,7"));

    [Theory]
    [InlineData("1,2,3")]
    [InlineData("12")]
    [InlineData("1,x")]
    [InlineData("1,1000001")]
    public void ParseCorner_NoCorner_Throws(string text) => Assert.Throws<FormatException>(() => ParsedCommand.ParseCorner(text));

    [Theory]
    [InlineData("nan")]
    [InlineData("infinity")]
    [InlineData("1e999")]
    public void TryParseDecimal_NotFinite_IsFalse(string text) => Assert.False(ParsedCommand.TryParseDecimal(text, out _));
}
