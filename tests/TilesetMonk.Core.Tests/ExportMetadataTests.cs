namespace TilesetMonk.Tests;

public sealed class ExportMetadataTests
{
    [Theory]
    [InlineData("Monk & <tiles>", true)]
    [InlineData("A \U0001F600 b", true)]
    [InlineData(" ", false)]
    [InlineData("two\nlines", false)]
    public void IsValid_Text_IsOneLineThatXmlCanHold(string text, bool expected) =>
        Assert.Equal(expected, ExportMetadata.IsValid(text));

    // Made in code: half a surrogate pair cannot be written as the argument of an attribute.
    [Fact]
    public void IsValid_CharactersXmlCannotHold_IsFalse()
    {
        Assert.False(ExportMetadata.IsValid("a" + (char)0xD83D));
        Assert.False(ExportMetadata.IsValid((char)0xDE00 + "a"));
        Assert.False(ExportMetadata.IsValid("a" + (char)0xFFFE));
    }

    [Fact]
    public void IsValid_TooLong_IsFalse() => Assert.False(ExportMetadata.IsValid(new string('a', ExportMetadata.MaxLength + 1)));
}
