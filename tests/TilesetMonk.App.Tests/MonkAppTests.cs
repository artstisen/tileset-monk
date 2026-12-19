using System.Text;
using AsciiCanvas;

namespace TilesetMonk.App.Tests;

/// <summary>The app without a window: events go in, and the session and the cells of the screen are checked.</summary>
public sealed class MonkAppTests : IDisposable
{
    private const double CellWidth = 8;
    private const double CellHeight = 16;

    private readonly string _folder = Directory.CreateTempSubdirectory("tmonk-app-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Step_ZoomNaN_IsRefusedAndTheAppGoesOn()
    {
        var app = Start(out var canvas);

        Type(app, "zoom nan");
        Type(app, "brush erase");

        Assert.Equal(BrushMode.Erase, app.Session.Brush.Mode);
        Assert.Contains("erase", Screen(canvas), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Step_HugeDrawingZoomedOutOnALargeScreen_IsShown()
    {
        // Higher than one picture can be, but narrow, so the test is quick.
        var app = Start(out var canvas, 60, 240, new CellSize(8, 19));

        Type(app, "grid 10 4096");
        Type(app, "zoom 0.25");

        Assert.Equal(4096, app.Session.Document.Rows);
        Assert.NotNull(canvas.PictureLayer);
        Assert.DoesNotContain("did not work", Screen(canvas), StringComparison.Ordinal);
    }

    [Fact]
    public void Step_ZoomOutAtTheLimit_LeavesTheDrawingWhereItIs()
    {
        var app = Start(out var canvas, 60, 240, new CellSize(8, 19));
        Type(app, "grid 10 4096");
        Type(app, "zoom 0.25");
        app.Step(new KeyEvent(Key.Down, KeyModifiers.Control | KeyModifiers.Shift));
        var before = (canvas.PictureLayer!.Scale, canvas.PictureLayer.OffsetY);
        Assert.True(before.OffsetY > 0);

        app.Step(new MouseEvent(10, 200, MouseButton.None, MouseAction.Wheel, -1, KeyModifiers.Control, 80, 3800));

        Assert.Equal(before.Scale, canvas.PictureLayer!.Scale, 9);
        Assert.Equal(before.OffsetY, canvas.PictureLayer.OffsetY, 6);
    }

    [Fact]
    public void Step_ScreenThatCannotBeDrawn_StillSaves()
    {
        var app = Start(out var canvas);
        var path = Path.Combine(_folder, "rescued.tmonk");

        // A brush tile that is not there: the panel cannot show it, whatever is closed.
        app.Session.Brush = app.Session.Brush with { Tile = 9999 };

        // As typed: each letter is a step, and each step fails to draw.
        foreach (var letter in $"save {path}")
        {
            app.Step(new TextEvent(letter.ToString()));
        }

        Assert.Contains("cannot be drawn", Screen(canvas), StringComparison.Ordinal);
        Assert.Contains("rescued.tmonk", Screen(canvas), StringComparison.Ordinal);
        app.Step(new KeyEvent(Key.Enter));

        Assert.True(File.Exists(path));
        Assert.Contains("Saved", Screen(canvas), StringComparison.Ordinal);
    }

    [Fact]
    public void Step_HelpInTheMiddleOfAStroke_EndsTheStroke()
    {
        var app = Start(out _);
        Mouse(app, MouseAction.Press, 4, 5);
        app.Step(new KeyEvent(Key.F1));
        var before = app.Session.Document.Cells.ToArray();

        Mouse(app, MouseAction.Move, 20, 5);

        Assert.Equal(before, app.Session.Document.Cells.ToArray());
    }

    [Fact]
    public void Step_ClearWhileAColorCodeIsTyped_ClearsTheCommandLine()
    {
        var app = Start(out var canvas);
        Type(app, "color 1");
        Click(app, canvas, " Hex ");
        app.Step(new TextEvent("ff00"));

        Click(app, canvas, " Clear ");

        Assert.DoesNotContain("ff00", Screen(canvas), StringComparison.Ordinal);
    }

    [Fact]
    public void Start_DamagedTileset_StartsWithTheBuiltInTiles()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "data", TilesetStore.FolderName)).FullName;
        var rows = string.Concat(Enumerable.Repeat(", \"\"", 49_999));
        File.WriteAllText(
            Path.Combine(folder, "01.tiles"),
            $$$"""{"format": "tileset-monk/tileset/1", "tileset": {"width": 3, "height": 5, "tiles": [{"name": "a", "rows": ["{{{new string('#', 50_000)}}}"{{{rows}}}]}]}}""");

        var app = Start(out var canvas);

        Assert.Equal(24, app.Session.Tiles.Count);
        Assert.Contains("saved tilesets could not be read", Screen(canvas), StringComparison.Ordinal);
    }

    [Fact]
    public void Step_AltGrLetter_IsTypedAndRunsNoShortcut()
    {
        var app = Start(out _);
        app.Session.Paint(1, 1, checkpoint: true);

        app.Step(new KeyEvent(Key.Z, KeyModifiers.Control | KeyModifiers.Alt));
        app.Step(new TextEvent("ż"));

        Assert.True(app.Session.Undo());
    }

    [Theory]
    [InlineData(PanelTab.Tiles)]
    [InlineData(PanelTab.Pixel)]
    public void Step_UndoInTheMiddleOfAStroke_EndsTheStroke(PanelTab tab)
    {
        var app = Start(out _);
        Type(app, $"tab {tab}");
        var before = app.Session.Document.Cells.ToArray();
        Mouse(app, MouseAction.Press, 4, 5);
        Mouse(app, MouseAction.Move, 10, 5);

        app.Step(new KeyEvent(Key.Z, KeyModifiers.Control));
        Mouse(app, MouseAction.Move, 20, 5);
        Mouse(app, MouseAction.Release, 20, 5);

        Assert.Equal(before, app.Session.Document.Cells.ToArray());
        Assert.True(app.Session.Document.Pixels.IsEmpty);
        Assert.False(app.Session.Undo());
        Assert.True(app.Session.Redo());
    }

    [Fact]
    public void Step_RenderThatCutsPixels_AsksFirst()
    {
        var app = Start(out _);
        var picture = SavePicture("flat.png");
        app.Session.UseTileset(new Tileset([new Tile("a", TileMask.Parse("#.", "..")), new Tile("b", TileMask.Parse("##", ".."))]));
        app.Session.SelectTileset(0);
        Type(app, "grid 20");
        Type(app, $"open {picture}");
        app.Session.DrawPixels([(59, 2)], 0xFF0000, checkpoint: true);
        app.Session.SelectTileset(1);

        Type(app, "process");
        Assert.Equal(60, app.Session.Document.Pixels.Width);
        app.Step(new KeyEvent(Key.Y));

        Assert.Equal(40, app.Session.Document.Pixels.Width);
    }

    [Fact]
    public void Step_HelpInANarrowWindow_LeavesThePanelAlone()
    {
        var app = Start(out var canvas, columns: 100);
        var panel = PanelOf(canvas);

        app.Step(new KeyEvent(Key.F1));

        Assert.Contains("Tileset Monk v", Screen(canvas), StringComparison.Ordinal);
        Assert.Equal(panel, PanelOf(canvas));
    }

    [Fact]
    public void Step_HelpAtTheStartSize_ShowsEveryLineWhole()
    {
        var app = Start(out var canvas);
        app.Step(new KeyEvent(Key.F1));
        var view = new ScreenLayout(canvas.Columns, canvas.Rows, 24, 32).View;

        // The scroll buttons are at the right of the first and the last row: no line may reach them.
        for (var page = 0; page < 10; page++)
        {
            for (var row = view.Y + 1; row < view.Bottom; row++)
            {
                Assert.Equal(" ", canvas.GetCell(view.Right - 5, row).Rune.ToString());
            }

            app.Step(new KeyEvent(Key.PageDown));
        }
    }

    [Theory]
    [InlineData(80, 20)]
    [InlineData(150, 14)]
    public void Step_ManagerInALowWindow_TakesArrowKeys(int columns, int rows)
    {
        var app = Start(out var canvas, columns, rows);
        Type(app, "tileset manage");

        app.Step(new KeyEvent(Key.Right));

        Assert.DoesNotContain("did not work", Screen(canvas), StringComparison.Ordinal);
    }

    [Fact]
    public void Step_HelpOverTheColorEditor_KeepsKeysFromIt()
    {
        var app = Start(out _);
        var color = app.Session.Colors[1];
        Type(app, "color 1");

        foreach (var key in (Key[])[Key.F1, Key.Up, Key.Up, Key.Enter])
        {
            app.Step(new KeyEvent(key));
        }

        Assert.Equal(color, app.Session.Colors[1]);
    }

    [Fact]
    public void Step_ColorEditorClosedWhileACodeIsTyped_ClearsTheCommandLine()
    {
        var app = Start(out var canvas);
        Type(app, "color 1");
        Click(app, canvas, " Hex ");
        app.Step(new TextEvent("ff00"));
        Assert.Contains("ff00", Screen(canvas), StringComparison.Ordinal);

        Click(app, canvas, " Done ");

        Assert.DoesNotContain("ff00", Screen(canvas).Split('\n')[^2], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("out size", "out size <WxH>")]
    [InlineData("out center now", "out center")]
    [InlineData("out edge", "out edge <#rrggbb>|auto")]
    [InlineData("out scale 1 2", "out scale <n>")]
    [InlineData("out at 12", "such as 12,30")]
    public void Step_OutSettingWithoutItsValue_SaysHowToWriteIt(string command, string expected)
    {
        var app = Start(out var canvas);

        Type(app, command);

        Assert.Contains(expected, Screen(canvas), StringComparison.Ordinal);
    }

    [Fact]
    public void Step_OutSettings_AllowSpacesAndFilesNamedAsOne()
    {
        var app = Start(out _);

        Type(app, "out size 300 x 200");
        Type(app, "out at 12, 30");
        Type(app, $"out {Path.Combine(_folder, "size big.png")}");

        Assert.Equal((300, 200, 12, 30), (app.Session.Frame.Width, app.Session.Frame.Height, app.Session.Frame.X, app.Session.Frame.Y));
        Assert.True(File.Exists(Path.Combine(_folder, "size big.png")));
    }

    [Theory]
    [InlineData("The \"Big\" One", "The \"Big\" One")]
    [InlineData("\"Whole\"", "Whole")]
    [InlineData("27\" screen", "27\" screen")]
    [InlineData("  two  spaces", "two  spaces")]
    public void Step_TitleWithQuotes_KeepsThem(string typed, string title)
    {
        var app = Start(out _);

        Type(app, $"metadata title {typed}");

        Assert.Equal(title, app.Session.Title);
    }

    [Fact]
    public void Step_OffsetClickAtTheLimit_LeavesTheNextClickItsUndoStep()
    {
        var app = Start(out var canvas);
        Type(app, "fill");
        Type(app, "fill offset 10");
        var layout = new ScreenLayout(canvas.Columns, canvas.Rows, app.Session.Tiles.Count, app.Session.Colors.Count);
        var row = Enumerable.Range(0, canvas.Rows).First(y => layout.ShadeOffsetButtonAt(canvas.Columns - 2, y) is not null || Enumerable.Range(0, canvas.Columns).Any(x => layout.ShadeOffsetButtonAt(x, y) is not null));
        int ColumnOf(int step) => Enumerable.Range(0, canvas.Columns).First(x => layout.ShadeOffsetButtonAt(x, row) == step);
        Mouse(app, MouseAction.Press, ColumnOf(1), row);

        Mouse(app, MouseAction.Press, ColumnOf(-1), row);
        app.Step(new KeyEvent(Key.Z, KeyModifiers.Control));

        Assert.Equal(10, app.Session.ShadeOffset);
    }

    [Theory]
    [InlineData("save", "photo.png")]
    [InlineData("savetiles", "photo.png")]
    [InlineData("export", "photo.png")]
    [InlineData("out", "photo.png")]
    public void Step_WritingToTheOpenPicture_NeverReplacesIt(string command, string name)
    {
        var app = Start(out _);
        var picture = SavePicture(name);
        var before = File.ReadAllBytes(picture);
        Type(app, $"open {picture}");

        Type(app, $"{command} {picture}");
        app.Step(new KeyEvent(Key.Y));

        Assert.Equal(before, File.ReadAllBytes(picture));
    }

    [Theory]
    [InlineData("save", "there.tmonk")]
    [InlineData("savetiles", "there.tiles")]
    [InlineData("export", "there.svg")]
    [InlineData("out", "there.png")]
    public void Step_WritingToAFileThatExists_AsksFirst(string command, string name)
    {
        var app = Start(out var canvas);
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, "mine");

        // Enter is no answer here: it may be the second of two quick ones.
        Type(app, $"{command} {path}");
        Assert.Contains("y/n", Screen(canvas), StringComparison.Ordinal);
        app.Step(new KeyEvent(Key.Enter));
        app.Step(new KeyEvent(Key.N));
        Assert.Equal("mine", File.ReadAllText(path));

        Type(app, $"{command} {path}");
        app.Step(new KeyEvent(Key.Y));
        Assert.NotEqual("mine", File.ReadAllText(path));

        // Written for this drawing: the next time needs no question.
        File.WriteAllText(path, "mine");
        Type(app, $"{command} {path}");
        Assert.NotEqual("mine", File.ReadAllText(path));
    }

    [Fact]
    public void Step_ExportedForAnotherDrawing_AsksAgain()
    {
        var app = Start(out _);
        var path = Path.Combine(_folder, "x.png");
        Type(app, $"export {path}");
        var before = File.ReadAllBytes(path);
        Type(app, $"open {SavePicture("photo.png")}");

        Type(app, $"export {path}");

        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData("save", ".tmonk")]
    [InlineData("savetiles", ".tiles")]
    public void Step_SaveWithoutAnExtension_AddsIt(string command, string extension)
    {
        var app = Start(out _);
        var path = Path.Combine(_folder, "my work");

        Type(app, $"{command} {path}");

        Assert.False(File.Exists(path));
        Assert.True(File.Exists(path + extension));
    }

    [Fact]
    public void Step_SaveButtonAfterARestart_DoesNotReplaceTheLastProject()
    {
        var project = Path.Combine(_folder, "last.tmonk");
        var app = Start(out _);
        app.Session.Paint(1, 1, checkpoint: true);
        Type(app, $"save {project}");

        var restarted = Start(out var canvas);
        Click(restarted, canvas, " Save ");

        Assert.DoesNotContain("last.tmonk", Screen(canvas), StringComparison.Ordinal);
    }

    [Fact]
    public void Step_ExportButtonAfterAnExport_WritesItAgain()
    {
        var path = Path.Combine(_folder, "again.png");
        var app = Start(out var canvas);
        Type(app, $"export {path} scale=2");

        Click(app, canvas, " Export PNG ");
        Assert.Contains("again.png scale=2", Screen(canvas), StringComparison.Ordinal);
        app.Step(new KeyEvent(Key.Escape));
        Type(app, $"open {SavePicture("photo.png")}");
        Click(app, canvas, " Export PNG ");

        Assert.Contains("photo-tiles.png", Screen(canvas), StringComparison.Ordinal);
    }

    [Fact]
    public void Step_TwoAppsOnOneDataFolder_NeitherDeletesWhatTheOtherAdded()
    {
        var first = Start(out _);
        var second = Start(out _);
        foreach (var command in (string[])["tileset add", "tileset add", "palette add", "palette add"])
        {
            Type(first, command);
        }

        Type(second, "tileset add");
        Type(second, "palette add");

        Assert.Equal((4, 4), (SavedFiles(TilesetStore.FolderName, "*.tiles"), SavedFiles(PaletteStore.FolderName, "*.colors")));
        var restarted = Start(out _);
        Assert.Equal((4, 4), (restarted.Session.Library.Count, restarted.Session.Palettes.Count));
    }

    [Fact]
    public void Step_DeleteThatIsPartlySavedAndUndone_LosesNoTileset()
    {
        // Replacing the second file fails, as when another program has it open, after the first one is written.
        var app = Start(out _);
        foreach (var command in (string[])["tileset add", "newtile x", "done", "tileset add", "newtile y", "done", "tileset 1"])
        {
            Type(app, command);
        }

        var second = Path.Combine(_folder, "data", TilesetStore.FolderName, "02.tiles");
        File.Delete(second);
        Directory.CreateDirectory(second);
        Type(app, "tileset delete");
        Directory.Delete(second);
        Type(app, "undo");

        var restarted = Start(out _);

        Assert.Equal([24, 25, 26], restarted.Session.Library.Sets.Select(tiles => tiles.Count));
    }

    [Fact]
    public void Step_SaveWhileAColorIsChosen_SavesTheColorShown()
    {
        var app = Start(out _);
        var path = Path.Combine(_folder, "color.tmonk");
        Type(app, "color 3");
        app.Step(new KeyEvent(Key.Up));
        var before = app.Session.Colors[3];

        Type(app, $"save {path}");

        Assert.NotEqual(before, app.Session.Colors[3]);
        Assert.Contains(app.Session.Colors[3], ProjectFile.Load(path).Document.Palette.Colors);
        Assert.False(app.Session.IsDirty);
        app.Session.Undo();
        Assert.Equal(before, app.Session.Colors[3]);
    }

    [Fact]
    public void Start_DamagedTilesetAndAPicture_StillSaysThatTilesetsAreNotSaved()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "data", TilesetStore.FolderName)).FullName;
        File.WriteAllText(Path.Combine(folder, "01.tiles"), "damaged");
        var canvas = new CellCanvas(150, 48);
        var app = new MonkApp(canvas, SavePicture("photo.png"), Path.Combine(_folder, "data"));

        app.Start();

        Assert.Contains("saved tilesets could not be read", Screen(canvas), StringComparison.Ordinal);
        Assert.NotNull(app.Session.SourceImage);
        Assert.Equal("damaged", File.ReadAllText(Path.Combine(folder, "01.tiles")));
    }

    [Fact]
    public void Start_FilesLeftByAStoppedSave_AreRemoved()
    {
        Start(out _);
        var left = Path.Combine(_folder, "data", TilesetStore.FolderName, $".01.tiles.{Guid.NewGuid():N}.tmp");
        File.WriteAllText(left, "half");

        Start(out _);

        Assert.False(File.Exists(left));
        Assert.Equal(1, SavedFiles(TilesetStore.FolderName, "*.tiles"));
    }

    [Fact]
    public void Step_PictureCutOff_SaysSo()
    {
        var app = Start(out var canvas);
        var noise = new RgbImage(64, 64);
        for (var i = 0; i < 64 * 64; i++)
        {
            noise[i % 64, i / 64] = (uint)(i * 7919);
        }

        var path = Path.Combine(_folder, "cut.png");
        ImageFile.SavePng(noise, path);
        var bytes = File.ReadAllBytes(path);
        File.WriteAllBytes(path, bytes[..(bytes.Length / 2)]);

        Type(app, $"open {path}");

        Assert.Contains("incomplete", Screen(canvas), StringComparison.Ordinal);
    }

    [Fact]
    public void Start_FirstFilesMissing_KeepsTheOthers()
    {
        var app = Start(out _);
        foreach (var command in (string[])["tileset add", "newtile mine", "tileset add", "palette add", "color 0 #123456", "palette add"])
        {
            Type(app, command);
        }

        File.Delete(Path.Combine(_folder, "data", TilesetStore.FolderName, "01.tiles"));
        File.Delete(Path.Combine(_folder, "data", PaletteStore.FolderName, "01.colors"));

        var restarted = Start(out _);

        Assert.Equal((2, 2), (restarted.Session.Library.Count, restarted.Session.Palettes.Count));
        Assert.Equal((2, 2), (SavedFiles(TilesetStore.FolderName, "*.tiles"), SavedFiles(PaletteStore.FolderName, "*.colors")));
        Assert.True(File.Exists(Path.Combine(_folder, "data", TilesetStore.FolderName, "01.tiles")));
    }

    [Fact]
    public void Step_AfterAFailedWrite_SavesAgain()
    {
        // A folder in the place of the file makes the write fail on every system.
        var app = Start(out var canvas);
        var blocked = Path.Combine(_folder, "data", TilesetStore.FolderName, "02.tiles");
        Directory.CreateDirectory(blocked);
        Type(app, "tileset add");
        Assert.Contains("could not be saved", Screen(canvas), StringComparison.Ordinal);

        Directory.Delete(blocked);
        app.Step(new KeyEvent(Key.F1));

        Assert.Equal(2, SavedFiles(TilesetStore.FolderName, "*.tiles"));
    }

    [Fact]
    public void Step_PictureOfAProjectGone_TilesetsAndGridStillWork()
    {
        var app = Start(out var canvas);
        var picture = SavePicture("gone.png");
        var project = Path.Combine(_folder, "gone.tmonk");
        Type(app, "grid 20");
        Type(app, $"open {picture}");
        Type(app, $"save {project}");
        File.Delete(picture);
        Type(app, $"open {project}");
        var before = app.Session.Document.Cells.ToArray();

        Type(app, "tiles letters");
        Assert.Equal(2, app.Session.Library.Count);
        Assert.Equal(before, app.Session.Document.Cells.ToArray());
        Assert.Contains("not converted", Screen(canvas), StringComparison.Ordinal);
        Type(app, "grid 30");

        Assert.Equal(30, app.Session.Document.Columns);
        app.Session.Resample(10);
        Assert.Equal(10, app.Session.Document.Columns);
    }

    [Fact]
    public void Step_PreChangedAfterSaving_MarksTheProjectButProcessNeedsNoQuestion()
    {
        var app = Start(out var canvas);
        Type(app, $"open {SavePicture("photo.png")}");
        Type(app, $"save {Path.Combine(_folder, "pre.tmonk")}");
        Assert.False(app.Session.IsDirty);

        Type(app, "pre dark 50");
        Assert.True(app.Session.IsDirty);
        Type(app, "process");

        Assert.Contains("Converted", Screen(canvas), StringComparison.Ordinal);
    }

    [Fact]
    public void Step_ClearAfterATitleChangedInASavedProject_AsksFirst()
    {
        var app = Start(out var canvas);
        Type(app, $"save {Path.Combine(_folder, "title.tmonk")}");
        Type(app, "metadata title Monk");

        Click(app, canvas, " Clear ");

        Assert.Equal("Monk", app.Session.Title);
        Assert.Contains("y/n", Screen(canvas), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("tile duplicate 2")]
    [InlineData("undo")]
    public void Step_TilesMoveWhileOneIsEdited_NeverEditsAnother(string command)
    {
        var app = Start(out var canvas);
        Type(app, "tile duplicate 2");
        Type(app, "edit 7");
        var name = app.Session.Tiles[7].Name;
        Assert.Contains($"Tile 7: {name}", Screen(canvas), StringComparison.Ordinal);

        Type(app, command);

        Assert.DoesNotContain("Tile 7: ", Screen(canvas), StringComparison.Ordinal);
    }

    [Fact]
    public void Step_PointAtACell_ShowsTheNumbersThatCommandsTake()
    {
        var app = Start(out var canvas);
        Type(app, "fill auto off");
        Type(app, $"open {SavePicture("photo.png")}");
        Mouse(app, MouseAction.Move, 4, 5);
        Assert.Contains("bg 0", Screen(canvas), StringComparison.Ordinal);

        // Another palette and tileset are shown: the cell's color and tile are not in them.
        Type(app, "palette next");
        Mouse(app, MouseAction.Move, 5, 5);
        Assert.Contains("bg #204060", Screen(canvas), StringComparison.Ordinal);
        Type(app, "empty #ffffff #204060");

        Assert.Equal(0xFFFFFFu, app.Session.CanvasColor);
    }

    [Fact]
    public void Step_AnotherCommandTypedAtAQuestion_MeansNoAndIsTyped()
    {
        var app = Start(out var canvas);
        var path = Path.Combine(_folder, "art.tmonk");
        File.WriteAllText(path, "mine");
        Type(app, $"save {path}");

        TypeKeys(app, "fill my");

        Assert.Equal("mine", File.ReadAllText(path));
        Assert.Contains("> fill my", Screen(canvas), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("y", "y")]
    [InlineData("Y", "Y")]
    public void Step_YesTyped_AnswersAndIsNotTyped(string letter, string typed)
    {
        var app = Start(out var canvas);
        var path = Path.Combine(_folder, "art.tmonk");
        File.WriteAllText(path, "mine");
        Type(app, $"save {path}");

        app.Step(new KeyEvent(Key.Y));
        app.Step(new TextEvent(letter));

        Assert.NotEqual("mine", File.ReadAllText(path));
        Assert.DoesNotContain($"> {typed}", Screen(canvas), StringComparison.Ordinal);
    }

    [Fact]
    public void Step_QuitOrCloseWithUnsavedWork_AsksFirst()
    {
        var app = Start(out var canvas);
        Assert.False(canvas.InterceptClose);
        app.Session.Paint(1, 1, checkpoint: true);
        app.Step(new TextEvent("quit"));
        Assert.True(canvas.InterceptClose);

        Assert.True(app.Step(new KeyEvent(Key.Enter)));
        Assert.True(app.Step(new KeyEvent(Key.Enter)));
        Assert.True(app.Step(new KeyEvent(Key.N)));
        Assert.True(app.Step(new TextEvent("n")));
        Assert.True(app.Step(new CloseRequestedEvent()));
        Assert.Contains("y/n", Screen(canvas), StringComparison.Ordinal);

        // Closing again asks again, also over another question.
        Assert.True(app.Step(new CloseRequestedEvent()));
        Assert.False(app.Step(new KeyEvent(Key.Y)));
    }

    [Fact]
    public void Step_QuitWithNothingUnsaved_Leaves()
    {
        var app = Start(out var canvas);
        Type(app, $"open {SavePicture("photo.png")}");
        Assert.False(canvas.InterceptClose);

        Assert.False(app.Step(new CloseRequestedEvent()));
    }

    [Fact]
    public void Step_ClearAfterAnotherPictureOrAnUndonePixel_NeedsNoQuestion()
    {
        var app = Start(out var canvas);
        Type(app, $"open {SavePicture("a.png")}");
        Type(app, "metadata title T");
        Type(app, $"open {SavePicture("b.png")}");
        app.Session.DrawPixels([(1, 1)], 0xFF0000, checkpoint: true);
        Type(app, "undo");

        Click(app, canvas, " Clear ");

        Assert.Null(app.Session.SourceImage);
    }

    [Fact]
    public void Step_ClearAfterUndoBroughtPixelsBack_AsksFirst()
    {
        var app = Start(out var canvas);
        Type(app, $"open {SavePicture("a.png")}");
        app.Session.DrawPixels([(1, 1)], 0xFF0000, checkpoint: true);
        Type(app, "clear");
        Type(app, "undo");

        Click(app, canvas, " Clear ");

        Assert.False(app.Session.Document.Pixels.IsEmpty);
        app.Step(new KeyEvent(Key.N));
        Type(app, "metadata title T");
        Type(app, "pixels clear");
        Type(app, "undo");
        Type(app, "undo");
        Assert.True(app.Session.HasUnsavedChanges);
    }

    [Fact]
    public void Step_TilesAddedOverUnsavedEdits_AsksAndNoOnlyAddsThem()
    {
        var app = Start(out var canvas);
        Type(app, $"open {SavePicture("a.png")}");
        app.Session.Paint(1, 1, checkpoint: true);
        var before = app.Session.Document.Cells.ToArray();

        Type(app, "tiles letters");
        Assert.Contains("y/n", Screen(canvas), StringComparison.Ordinal);
        app.Step(new KeyEvent(Key.N));
        Assert.Equal(before, app.Session.Document.Cells.ToArray());
        Assert.Equal(2, app.Session.Library.Count);

        Type(app, "tiles reset");
        app.Step(new KeyEvent(Key.Y));
        Assert.NotEqual(before, app.Session.Document.Cells.ToArray());
        Assert.Equal(3, app.Session.Library.Count);
    }

    [Fact]
    public void Step_SavetilesOfAnotherTileset_AsksAgain()
    {
        var app = Start(out _);
        var path = Path.Combine(_folder, "x.tiles");
        Type(app, $"savetiles {path}");
        var before = File.ReadAllText(path);
        Type(app, "tileset add");
        Type(app, "newtile q");
        Type(app, "done");

        Type(app, $"savetiles {path}");

        Assert.Equal(before, File.ReadAllText(path));
    }

    // Letter by letter, as a keyboard sends it: a key press and then the text.
    private static void TypeKeys(MonkApp app, string text)
    {
        foreach (var letter in text)
        {
            app.Step(new KeyEvent(letter == ' ' ? Key.Space : Key.A + (letter - 'a')));
            app.Step(new TextEvent(letter.ToString()));
        }
    }

    private int SavedFiles(string store, string pattern) => Directory.GetFiles(Path.Combine(_folder, "data", store), pattern).Length;

    private string SavePicture(string name)
    {
        var path = Path.Combine(_folder, name);
        ImageFile.SavePng(new RgbImage(60, 30, 0x204060), path);
        return path;
    }

    private static string PanelOf(CellCanvas canvas) =>
        string.Join('\n', Screen(canvas).Split('\n')[1..^5].Select(line => line[^29..]));

    // A click on a text of the screen, such as a button.
    private static void Click(MonkApp app, CellCanvas canvas, string text)
    {
        var lines = Screen(canvas).Split('\n');
        var row = Array.FindIndex(lines, line => line.Contains(text, StringComparison.Ordinal));
        Assert.True(row >= 0, $"'{text}' is not on the screen.");
        var column = lines[row].IndexOf(text, StringComparison.Ordinal) + 1;
        Mouse(app, MouseAction.Press, column, row);
        Mouse(app, MouseAction.Release, column, row);
    }

    private MonkApp Start(out CellCanvas canvas, int columns = 150, int rows = 48, CellSize? cell = null)
    {
        canvas = new CellCanvas(columns, rows);
        canvas.ReportCellSize(cell ?? new CellSize(CellWidth, CellHeight));
        var app = new MonkApp(canvas, startFile: null, Path.Combine(_folder, "data"));
        app.Start();
        return app;
    }

    private static void Type(MonkApp app, string line)
    {
        app.Step(new TextEvent(line));
        app.Step(new KeyEvent(Key.Enter));
    }

    private static void Mouse(MonkApp app, MouseAction action, int column, int row) =>
        app.Step(new MouseEvent(
            column, row, MouseButton.Left, action, PixelX: (column + 0.5) * CellWidth, PixelY: (row + 0.5) * CellHeight));

    private static string Screen(CellCanvas canvas)
    {
        var text = new StringBuilder();
        for (var row = 0; row < canvas.Rows; row++)
        {
            for (var column = 0; column < canvas.Columns; column++)
            {
                text.Append(canvas.GetCell(column, row).Rune.ToString());
            }

            text.Append('\n');
        }

        return text.ToString();
    }
}
