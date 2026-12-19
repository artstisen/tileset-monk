namespace TilesetMonk.App.Tests;

public sealed class PathCompletionTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("tmonk-complete-").FullName;

    public PathCompletionTests()
    {
        File.WriteAllText(Path.Combine(_folder, "mosaic.png"), string.Empty);
        File.WriteAllText(Path.Combine(_folder, "mosaic2.png"), string.Empty);
        File.WriteAllText(Path.Combine(_folder, "notes.txt"), string.Empty);
        Directory.CreateDirectory(Path.Combine(_folder, "pictures"));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Complete_OneMatch_CompletesTheName()
    {
        var completion = PathCompletion.Complete($"open {_folder}{Path.DirectorySeparatorChar}no")!;

        Assert.Equal($"open {Path.Combine(_folder, "notes.txt")}", completion.Line);
        Assert.Single(completion.Candidates);
    }

    [Fact]
    public void Complete_SeveralMatches_CompletesAsFarAsTheyAgree()
    {
        var completion = PathCompletion.Complete($"colors from {_folder}/mo")!;

        Assert.Equal($"colors from {_folder}/mosaic", completion.Line);
        Assert.Equal(["mosaic.png", "mosaic2.png"], completion.Names);
        Assert.Equal($"colors from {_folder}/mosaic2.png", completion.Candidates[1]);
    }

    [Fact]
    public void Complete_Folder_EndsWithTheSeparatorTyped()
    {
        var completion = PathCompletion.Complete($"save {_folder}/pic")!;

        Assert.Equal($"save {_folder}/pictures/", completion.Line);
    }

    [Fact]
    public void Complete_NoMatch_GivesNoCandidates()
    {
        var completion = PathCompletion.Complete($"open {_folder}/zzz")!;

        Assert.Empty(completion.Candidates);
        Assert.Equal($"open {_folder}/zzz", completion.Line);
    }

    [Theory]
    [InlineData("zoom in")]
    [InlineData("open")]
    [InlineData("export a.png scale=2")]
    [InlineData("open \"my file")]
    public void Complete_NotAFileName_IsNull(string line) => Assert.Null(PathCompletion.Complete(line));

    [Fact]
    public void Complete_UpperCaseOnWindows_MatchesAnyCase()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Names match by case on Linux and macOS.");

        var completion = PathCompletion.Complete($"open {_folder}/MOS")!;

        Assert.Equal(2, completion.Candidates.Count);
    }

    [Fact]
    public void Complete_Tiles_CompletesAFolder()
    {
        var completion = PathCompletion.Complete($"tiles {_folder}/pic")!;

        Assert.Equal($"tiles {_folder}/pictures/", completion.Line);
    }

    [Fact]
    public void Complete_SaveTiles_CompletesAFile()
    {
        var completion = PathCompletion.Complete($"savetiles {_folder}/no")!;

        Assert.Equal($"savetiles {_folder}/notes.txt", completion.Line);
    }

    [Fact]
    public void Complete_HomeFolder_KeepsTheTildeAsTyped()
    {
        var completion = PathCompletion.Complete($"open ~{Path.DirectorySeparatorChar}");

        Assert.NotNull(completion);
        Assert.StartsWith($"open ~{Path.DirectorySeparatorChar}", completion.Line, StringComparison.Ordinal);
    }

    [Fact]
    public void Complete_Stamp_CompletesItsFile() =>
        Assert.Equal($"stamp {_folder}/notes.txt", PathCompletion.Complete($"stamp {_folder}/no")!.Line);
}
