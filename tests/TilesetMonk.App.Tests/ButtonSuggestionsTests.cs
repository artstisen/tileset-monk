namespace TilesetMonk.App.Tests;

public sealed class ButtonSuggestionsTests
{
    private static readonly string _picture = Path.Combine(Path.GetTempPath(), "pics", "mosaic.png");

    [Fact]
    public void For_EarlierCommandsThatWrite_ComeAfterTheExampleNewestFirstAndOnlyTheirKind()
    {
        string[] earlier = ["export b.svg", "zoom in", "export a.png scale=2", "export old.png", "export a.png scale=2"];

        var suggestions = ButtonSuggestions.For(ActionButton.ExportPng, earlier, null, null);

        Assert.Equal(["export ~/Pictures/my project.png scale=4", "export a.png scale=2", "export old.png"], suggestions);
    }

    [Fact]
    public void For_PictureOpen_SuggestsNamesNextToIt()
    {
        var folder = Path.GetDirectoryName(_picture)!;

        Assert.Equal($"open {folder}{Path.DirectorySeparatorChar}", ButtonSuggestions.For(ActionButton.Open, [], null, _picture)[0]);
        Assert.Equal($"save {Path.Combine(folder, "mosaic.tmonk")}", ButtonSuggestions.For(ActionButton.Save, [], null, _picture)[0]);
        Assert.Equal($"export {Path.Combine(folder, "mosaic-tiles.png")}", ButtonSuggestions.For(ActionButton.ExportPng, [], null, _picture)[0]);
        Assert.Equal($"colors from {folder}{Path.DirectorySeparatorChar}", ButtonSuggestions.For(ActionButton.ColorsFrom, [], null, _picture)[0]);
    }

    [Fact]
    public void For_ProjectSaved_SuggestsItsFile()
    {
        var project = Path.Combine(Path.GetTempPath(), "work", "city.tmonk");

        Assert.Equal($"save {project}", ButtonSuggestions.For(ActionButton.Save, [], project, _picture)[0]);
    }

    [Theory]
    [InlineData(ActionButton.Open, "open ~/Pictures/picture.png")]
    [InlineData(ActionButton.Save, "save ~/Documents/my project.tmonk")]
    [InlineData(ActionButton.ExportSvg, "export ~/Pictures/my project.svg style=rounded")]
    [InlineData(ActionButton.ColorsFrom, "colors from ~/Pictures/colors.png")]
    [InlineData(ActionButton.ExportPng, "export ~/Pictures/my project.png scale=4")]
    [InlineData(ActionButton.Stamp, "stamp ~/Pictures/figure.png")]
    [InlineData(ActionButton.OutPng, "out ~/Pictures/social.png")]
    [InlineData(ActionButton.OutSvg, "out ~/Pictures/social.svg")]
    public void For_NothingEarlier_GivesAnExample(ActionButton button, string example) =>
        Assert.Equal([example], ButtonSuggestions.For(button, [], null, null));

    [Fact]
    public void For_Help_IsEmpty() => Assert.Empty(ButtonSuggestions.For(ActionButton.Help, ["help"], null, null));

    [Theory]
    [InlineData(ActionButton.Save, "save", false)]
    [InlineData(ActionButton.Save, "save my file.tmonk", true)]
    [InlineData(ActionButton.ExportSvg, "export my file.svg style=gap", true)]
    [InlineData(ActionButton.ExportSvg, "export my file.png", false)]
    [InlineData(ActionButton.ColorsFrom, "colors 32", false)]
    [InlineData(ActionButton.ColorsFrom, "colors from x.png", true)]
    [InlineData(ActionButton.Open, "OPEN x.png", true)]
    public void Matches_Line_IsTrueForItsKindWithAFile(ActionButton button, string line, bool expected) =>
        Assert.Equal(expected, ButtonSuggestions.Matches(button, line));

    [Fact]
    public void For_FileAtTheRootOfADrive_WritesOneSeparator()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!;

        var suggestion = ButtonSuggestions.For(ActionButton.Open, [], null, Path.Combine(root, "picture.png"))[0];

        Assert.Equal($"open {root}", suggestion);
    }

    [Fact]
    public void For_Clear_IsEmpty() => Assert.Empty(ButtonSuggestions.For(ActionButton.Clear, ["clear"], null, null));

    [Fact]
    public void For_Stamp_GivesEarlierStampsThenTheFolderThenAnExample()
    {
        var picture = Path.Combine(Path.GetTempPath(), "pics", "street.png");

        var lines = ButtonSuggestions.For(ActionButton.Stamp, ["open a.png", "stamp monk.png", "stamp"], null, picture);

        Assert.Equal(["stamp monk.png", $"stamp {Path.GetDirectoryName(picture)}{Path.DirectorySeparatorChar}", "stamp ~/Pictures/figure.png"], lines);
    }

    [Fact]
    public void For_Out_GivesThoseOfThisDrawingThenANameNextToTheFileThenEarlierOnes()
    {
        var project = Path.Combine(Path.GetTempPath(), "pics", "social.tmonk");

        var lines = ButtonSuggestions.For(ActionButton.OutPng, ["out size 1280x640", "out a b.png", "out c.svg", "export d.png"], project, null);

        var next = $"out {Path.Combine(Path.GetTempPath(), "pics", "social-out.png")}";
        Assert.Equal([next, "out a b.png", "out ~/Pictures/social.png"], lines);
        Assert.Equal(["out z.png", next, "out a b.png", "out ~/Pictures/social.png"], ButtonSuggestions.For(ActionButton.OutPng, ["out a b.png"], project, null, ["out c.svg", "out z.png"]));
    }

    [Fact]
    public void For_ExportFromAFolderWithAnEqualsSign_IsReadAsAFileName()
    {
        var project = Path.Combine(Path.GetTempPath(), "my a=b dir", "x.tmonk");

        var line = ButtonSuggestions.For(ActionButton.ExportPng, [], project, null)[0];

        Assert.True(ButtonSuggestions.Matches(ActionButton.ExportPng, line));
        Assert.Equal(1, ParsedCommand.Parse(line).FirstSetting(0));
    }
}
