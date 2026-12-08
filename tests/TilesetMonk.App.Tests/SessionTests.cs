namespace TilesetMonk.App.Tests;

public sealed class SessionTests
{
    [Fact]
    public void Paint_ThenUndo_RestoresCell()
    {
        var session = new Session { Brush = new Brush(3, 5, 7, BrushMode.All) };

        session.Paint(2, 1, checkpoint: true);
        var painted = session.Document[2, 1];
        session.Undo();

        Assert.Equal(new TileCell(3, 5, 7), painted);
        Assert.Equal(default, session.Document[2, 1]);
    }

    [Fact]
    public void Paint_StrokeWithOneCheckpoint_UndoesWholeStroke()
    {
        var session = new Session { Brush = new Brush(1, 2, 0, BrushMode.All) };

        session.Paint(0, 0, checkpoint: true);
        session.Paint(1, 0, checkpoint: false);
        session.Undo();

        Assert.Equal(default, session.Document[0, 0]);
        Assert.Equal(default, session.Document[1, 0]);
        Assert.False(session.Undo());
    }

    [Fact]
    public void Paint_SameLook_ChangesNothingAndAddsNoUndo()
    {
        var session = new Session { Brush = new Brush(0, 0, 0, BrushMode.All) };

        var changed = session.Paint(0, 0, checkpoint: true);

        Assert.False(changed);
        Assert.False(session.Undo());
    }

    [Theory]
    [InlineData(BrushMode.Tile, 4, 0, 0)]
    [InlineData(BrushMode.Colors, 0, 2, 3)]
    public void Paint_Mode_ChangesOnlyItsPart(BrushMode mode, int tile, int fg, int bg)
    {
        var session = new Session { Brush = new Brush(4, 2, 3, mode) };

        session.Paint(0, 0, checkpoint: false);

        Assert.Equal(new TileCell(tile, (byte)fg, (byte)bg), session.Document[0, 0]);
    }

    [Fact]
    public void Pick_Cell_CopiesItIntoBrushAndKeepsMode()
    {
        var session = new Session { Brush = new Brush(4, 2, 3, BrushMode.Colors) };
        session.Document[5, 5] = new TileCell(9, 10, 11);

        session.Pick(5, 5);

        Assert.Equal(new Brush(9, 10, 11, BrushMode.Colors), session.Brush);
    }

    [Fact]
    public void ResizeDocument_Smaller_KeepsTopLeftCells()
    {
        var session = new Session();
        session.Document[1, 1] = new TileCell(2, 3, 4);

        session.ResizeDocument(10, 5);

        Assert.Equal(10, session.Document.Columns);
        Assert.Equal(5, session.Document.Rows);
        Assert.Equal(new TileCell(2, 3, 4), session.Document[1, 1]);
    }

    [Fact]
    public void SetColor_RaisesAppearanceChangedAndUndoRestoresColor()
    {
        var session = new Session();
        var raised = 0;
        session.AppearanceChanged += () => raised++;
        var before = session.Document.Palette[2];

        session.SetColor(2, 0x123456);
        var after = session.Document.Palette[2];
        session.Undo();

        Assert.Equal(0x123456u, after);
        Assert.Equal(before, session.Document.Palette[2]);
        Assert.Equal(2, raised);
    }

    [Fact]
    public void AddTile_AddsEmptyTileAtEnd()
    {
        var session = new Session();
        var count = session.Document.Tileset.Count;

        var index = session.AddTile("mine");

        Assert.Equal(count, index);
        Assert.Equal(0, session.Document.Tileset[index].Mask.SetCount);
    }

    [Fact]
    public void Reconvert_WithoutPicture_Throws() =>
        Assert.Throws<InvalidOperationException>(() => new Session().Reconvert());

    [Fact]
    public void SetOutline_ThenUndo_RestoresHiddenOutline()
    {
        var session = new Session();
        var outline = new TileOutline { Visible = true, Color = 0x202020, Width = 0.2 };

        session.SetOutline(outline);
        var set = session.Document.Outline;
        session.Undo();

        Assert.Equal(outline, set);
        Assert.False(session.Document.Outline.Visible);
    }
}
