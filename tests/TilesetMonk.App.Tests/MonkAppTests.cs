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
        var app = Start(out var canvas, 480, 110, new CellSize(8, 19));

        Type(app, "grid 4096 2000");
        Type(app, "zoom 0.25");

        Assert.Equal(4096, app.Session.Document.Columns);
        Assert.NotNull(canvas.PictureLayer);
        Assert.DoesNotContain("did not work", Screen(canvas), StringComparison.Ordinal);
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
        var picture = Path.Combine(_folder, "flat.png");
        ImageFile.SavePng(new RgbImage(60, 30, 0x204060), picture);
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
