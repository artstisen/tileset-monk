namespace TilesetMonk.Tests;

public sealed class ProjectFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("tmonk-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void SaveThenLoad_Project_KeepsEverything()
    {
        var document = TestData.SampleDocument();
        var source = Path.Combine(_folder, "pictures", "city.png");
        var conversion = new ConversionOptions { Columns = 8, Rows = 2, PaletteSize = 4 };
        var path = Path.Combine(_folder, "city.tmonk");

        ProjectFile.Save(new TileProject(document, source, conversion), path);
        var loaded = ProjectFile.Load(path);

        Assert.Equal(document.Cells.ToArray(), loaded.Document.Cells.ToArray());
        Assert.Equal(document.Palette.Colors, loaded.Document.Palette.Colors);
        Assert.Equal(document.Tileset.Tiles, loaded.Document.Tileset.Tiles);
        Assert.Equal(source, loaded.SourceImage);
        Assert.Equal(conversion, loaded.Conversion);
        Assert.Contains("\"sourceImage\": \"pictures/city.png\"", File.ReadAllText(path), StringComparison.Ordinal);
    }

    [Fact]
    public void SaveThenLoad_Tileset_KeepsTiles()
    {
        var tiles = TestData.ExampleTiles();
        var path = Path.Combine(_folder, "examples.tiles");

        ProjectFile.SaveTileset(tiles, path);

        Assert.Equal(tiles.Tiles, ProjectFile.LoadTileset(path).Tiles);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{ "format": "something/else", "tileset": { "width": 1, "height": 1, "tiles": [] } }""")]
    public void LoadTileset_BadFile_ThrowsInvalidData(string content)
    {
        var path = Path.Combine(_folder, "bad.tiles");
        File.WriteAllText(path, content);

        Assert.Throws<InvalidDataException>(() => ProjectFile.LoadTileset(path));
    }

    [Fact]
    public void Load_CellOutsidePalette_ThrowsInvalidData()
    {
        var path = Path.Combine(_folder, "bad.tmonk");
        ProjectFile.Save(new TileProject(TestData.SampleDocument()), path);
        File.WriteAllText(path, File.ReadAllText(path).Replace("0:1:0 ", "0:9:0 ", StringComparison.Ordinal));

        Assert.Throws<InvalidDataException>(() => ProjectFile.Load(path));
    }

    [Fact]
    public void SaveThenLoad_Outline_KeepsIt()
    {
        var document = TestData.SampleDocument();
        document.Outline = new TileOutline { Visible = true, Color = 0x202830, Width = 0.3 };
        var path = Path.Combine(_folder, "outline.tmonk");

        ProjectFile.Save(new TileProject(document), path);

        Assert.Equal(document.Outline, ProjectFile.Load(path).Document.Outline);
    }

    [Fact]
    public void SaveThenLoad_KeepPalette_KeepsIt()
    {
        var path = Path.Combine(_folder, "kept.tmonk");
        var conversion = new ConversionOptions { Columns = 8, PaletteSize = 4, KeepPalette = true, SampledPalette = true };

        ProjectFile.Save(new TileProject(TestData.SampleDocument(), Conversion: conversion), path);
        var loaded = ProjectFile.Load(path).Conversion!;

        Assert.True(loaded.KeepPalette);
        Assert.True(loaded.SampledPalette);
    }

    [Fact]
    public void SaveThenLoad_Preprocessing_KeepsIt()
    {
        var path = Path.Combine(_folder, "pre.tmonk");
        var settings = new Preprocessing(Dark: 20, Mid: -15, Bright: 40, Sharpen: 60, Saturation: -30, Invert: true, Mode: ColorMode.BlackWhite, Contrast: 25)
        {
            Shifts = [new ColorShift(0x8A6A5A, 0x4060A0, 35)],
        };
        var conversion = new ConversionOptions { Columns = 8, Preprocessing = settings };

        ProjectFile.Save(new TileProject(TestData.SampleDocument(), Conversion: conversion), path);

        Assert.Equal(settings, ProjectFile.Load(path).Conversion!.Preprocessing);
    }

    [Fact]
    public void Load_SharpenOutOfRange_ThrowsInvalidData()
    {
        var path = Path.Combine(_folder, "bad-pre.tmonk");
        var conversion = new ConversionOptions { Columns = 8, Preprocessing = new Preprocessing(Sharpen: 60) };
        ProjectFile.Save(new TileProject(TestData.SampleDocument(), Conversion: conversion), path);
        File.WriteAllText(path, File.ReadAllText(path).Replace("\"sharpen\": 60", "\"sharpen\": 600", StringComparison.Ordinal));

        Assert.Throws<InvalidDataException>(() => ProjectFile.Load(path));
    }

    [Fact]
    public void Load_UnknownPreprocessingMode_ThrowsInvalidData()
    {
        var path = Path.Combine(_folder, "bad-mode.tmonk");
        var conversion = new ConversionOptions { Columns = 8, Preprocessing = new Preprocessing(Mode: ColorMode.Gray) };
        ProjectFile.Save(new TileProject(TestData.SampleDocument(), Conversion: conversion), path);
        File.WriteAllText(path, File.ReadAllText(path).Replace("\"mode\": \"gray\"", "\"mode\": \"sepia\"", StringComparison.Ordinal));

        Assert.Throws<InvalidDataException>(() => ProjectFile.Load(path));
    }

    [Fact]
    public void Load_ToneAtSmallestInt_ThrowsInvalidData()
    {
        var path = Path.Combine(_folder, "min.tmonk");
        ProjectFile.Save(new TileProject(TestData.SampleDocument(), Conversion: new ConversionOptions { Columns = 8 }), path);
        File.WriteAllText(path, File.ReadAllText(path).Replace("\"dark\": 0", "\"dark\": -2147483648", StringComparison.Ordinal));

        Assert.Throws<InvalidDataException>(() => ProjectFile.Load(path));
    }

    [Theory]
    [InlineData("\"columns\": 77", "\"columns\": 0")]
    [InlineData("\"columns\": 77", "\"columns\": 5000")]
    [InlineData("\"paletteSize\": 32", "\"paletteSize\": 0")]
    [InlineData("\"rows\": null", "\"rows\": -3")]
    [InlineData("\"tileCount\": null", "\"tileCount\": 0")]
    [InlineData("\"tileCount\": null", "\"tileCount\": 300")]
    public void Load_ConversionSettingOutOfRange_ThrowsInvalidData(string setting, string bad)
    {
        var path = Path.Combine(_folder, "conversion.tmonk");
        ProjectFile.Save(new TileProject(TestData.SampleDocument(), Conversion: new ConversionOptions { Columns = 77 }), path);
        var text = File.ReadAllText(path);
        Assert.Contains(setting, text, StringComparison.Ordinal);
        File.WriteAllText(path, text.Replace(setting, bad, StringComparison.Ordinal));

        Assert.Throws<InvalidDataException>(() => ProjectFile.Load(path));
    }

    [Theory]
    [InlineData("\"tiles\": [")]
    [InlineData("\"rows\": [")]
    public void LoadTileset_NullItemInList_ThrowsInvalidData(string list)
    {
        var path = Path.Combine(_folder, "null.tiles");
        ProjectFile.SaveTileset(TestData.SampleDocument().Tileset, path);
        var text = File.ReadAllText(path);
        File.WriteAllText(path, text.Insert(text.IndexOf(list, StringComparison.Ordinal) + list.Length, "null, "));

        Assert.Throws<InvalidDataException>(() => ProjectFile.LoadTileset(path));
    }

    [Fact]
    public void Save_AnySystem_UsesLineFeedsOnly()
    {
        var path = Path.Combine(_folder, "lines.tmonk");

        ProjectFile.Save(new TileProject(TestData.SampleDocument()), path);

        Assert.DoesNotContain('\r', File.ReadAllText(path));
    }

    [Fact]
    public void Save_TileCount_IsLoadedAgain()
    {
        var path = Path.Combine(_folder, "count.tmonk");
        var conversion = new ConversionOptions { Columns = 8, TileCount = 16 };

        ProjectFile.Save(new TileProject(TestData.SampleDocument(), Conversion: conversion), path);

        Assert.Equal(16, ProjectFile.Load(path).Conversion!.TileCount);
    }

    [Fact]
    public void SaveAndLoad_ShadeOffset_IsKeptAndChecked()
    {
        var path = Path.Combine(_folder, "offset.tmonk");
        ProjectFile.Save(new TileProject(TestData.SampleDocument(), ShadeOffset: 0.3), path);
        Assert.Equal(0.3, ProjectFile.Load(path).ShadeOffset);

        var text = File.ReadAllText(path);
        File.WriteAllText(path, text.Replace("\"shadeOffset\": 0.3", "\"shadeOffset\": 11", StringComparison.Ordinal));
        Assert.Throws<InvalidDataException>(() => ProjectFile.Load(path));

        // A project saved before the offset existed.
        File.WriteAllText(path, text.Replace("\"shadeOffset\": 0.3", "\"other\": 7", StringComparison.Ordinal));
        Assert.Equal(ColorMath.DefaultShadeOffset, ProjectFile.Load(path).ShadeOffset);
    }

    [Fact]
    public void SaveAndLoad_Pixels_KeepsThem()
    {
        var path = Path.Combine(_folder, "pixels.tmonk");
        var document = TestData.SampleDocument();
        document.Pixels = document.Pixels.With([(0, 0, 0xFF0000u), (1, 0, 0xFF0000u), (5, 0, 0x00FF00u), (2, 9, 0x000000u)]);
        document.PixelsVisible = false;

        ProjectFile.Save(new TileProject(document), path);
        var loaded = ProjectFile.Load(path).Document;

        Assert.Contains("\"0: 0x2#ff0000 5x1#00ff00\"", File.ReadAllText(path), StringComparison.Ordinal);
        Assert.Equal(document.Pixels.Runs(), loaded.Pixels.Runs());
        Assert.False(loaded.PixelsVisible);
    }

    [Fact]
    public void SaveAndLoad_Shades_KeepsThem()
    {
        var path = Path.Combine(_folder, "shades.tmonk");

        ProjectFile.Save(new TileProject(TestData.SampleDocument(), Shades: new Dictionary<int, int> { [1] = 0 }), path);

        Assert.Equal(new Dictionary<int, int> { [1] = 0 }, ProjectFile.Load(path).Shades);
        ProjectFile.Save(new TileProject(TestData.SampleDocument()), path);
        Assert.Null(ProjectFile.Load(path).Shades);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("1:99")]
    [InlineData("1:0\", \"1:0")]
    public void Load_BadShades_ThrowsInvalidData(string shade)
    {
        var path = Path.Combine(_folder, "badshades.tmonk");
        ProjectFile.Save(new TileProject(TestData.SampleDocument(), Shades: new Dictionary<int, int> { [1] = 0 }), path);
        File.WriteAllText(path, File.ReadAllText(path).Replace("\"1:0\"", $"\"{shade}\"", StringComparison.Ordinal));

        Assert.Throws<InvalidDataException>(() => ProjectFile.Load(path));
    }

    [Theory]
    [InlineData("1:1", 0)]
    [InlineData("1:0\", \"0:1", 0)]
    [InlineData("1:0\", \"2:1", 1)]
    public void Load_ShadeOfAShade_IsAnOrdinaryColor(string shade, int left)
    {
        var path = Path.Combine(_folder, "shadeofshade.tmonk");
        ProjectFile.Save(new TileProject(TestData.SampleDocument(), Shades: new Dictionary<int, int> { [1] = 0 }), path);
        File.WriteAllText(path, File.ReadAllText(path).Replace("\"1:0\"", $"\"{shade}\"", StringComparison.Ordinal));

        Assert.Equal(left, ProjectFile.Load(path).Shades!.Count);
    }

    [Fact]
    public void Load_SourceImageThatIsNoPath_ThrowsInvalidData()
    {
        var path = Path.Combine(_folder, "badsource.tmonk");
        ProjectFile.Save(new TileProject(TestData.SampleDocument(), SourceImage: Path.Combine(_folder, "picture.png")), path);
        File.WriteAllText(path, File.ReadAllText(path).Replace("picture.png", "a\\u0000b", StringComparison.Ordinal));

        Assert.Throws<InvalidDataException>(() => ProjectFile.Load(path));
    }

    [Fact]
    public void SaveAndLoad_NoPixels_GivesATransparentLayer()
    {
        var path = Path.Combine(_folder, "nopixels.tmonk");

        ProjectFile.Save(new TileProject(TestData.SampleDocument()), path);

        Assert.True(ProjectFile.Load(path).Document.Pixels.IsEmpty);
    }

    [Theory]
    [InlineData("no row")]
    [InlineData("10: 0x1#ff0000")]
    [InlineData("99: 0x1#ff0000")]
    [InlineData("0: 0x0#ff0000")]
    [InlineData("0: 23x2#ff0000")]
    [InlineData("0: 0x2147483647#ff0000")]
    [InlineData("0: 0x1#red")]
    [InlineData("0: x1#ff0000")]
    [InlineData("0: 1")]
    [InlineData("0: 0x2#ff0000 1x1#00ff00")]
    [InlineData("0: 3x1#ff0000 0x1#00ff00")]
    [InlineData("0: 0x1#ff0000\", \"0: 1x1#ff0000")]
    public void Load_BadPixels_ThrowsInvalidData(string row)
    {
        var path = Path.Combine(_folder, "badpixels.tmonk");
        var document = TestData.SampleDocument();
        document.Pixels = document.Pixels.With([(0, 0, 0xFF0000u)]);
        ProjectFile.Save(new TileProject(document), path);
        File.WriteAllText(path, File.ReadAllText(path).Replace("0: 0x1#ff0000", row, StringComparison.Ordinal));

        Assert.Throws<InvalidDataException>(() => ProjectFile.Load(path));
    }

    [Theory]
    [InlineData("\"scale\": 5", "\"scale\": 0")]
    [InlineData("\"style\": \"gap\"", "\"style\": \"7\"")]
    [InlineData("\"style\": \"gap\"", "\"style\": \"round\"")]
    [InlineData("\"x\": -3", "\"x\": -2147483648")]
    public void Load_BadFrame_ThrowsInvalidData(string from, string to)
    {
        var path = Path.Combine(_folder, "frame.tmonk");
        var frame = new ExportFrame(300, 200, 5, -3, 7) { Style = PixelStyle.Gap };
        ProjectFile.Save(new TileProject(TestData.SampleDocument(), Frame: frame), path);
        Assert.Equal(frame, ProjectFile.Load(path).Frame);
        var text = File.ReadAllText(path);
        Assert.Contains(from, text, StringComparison.Ordinal);

        File.WriteAllText(path, text.Replace(from, to, StringComparison.Ordinal));

        Assert.Throws<InvalidDataException>(() => ProjectFile.Load(path));
    }

    [Fact]
    public void Load_TitleOfTwoLines_ThrowsInvalidData()
    {
        var path = Path.Combine(_folder, "title.tmonk");
        ProjectFile.Save(new TileProject(TestData.SampleDocument(), Title: "one line"), path);
        Assert.Equal("one line", ProjectFile.Load(path).Title);
        File.WriteAllText(path, File.ReadAllText(path).Replace("one line", "two\\nlines", StringComparison.Ordinal));

        Assert.Throws<InvalidDataException>(() => ProjectFile.Load(path));
    }
}
