namespace TilesetMonk.App.Tests;

public sealed class SessionTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("tmonk-session-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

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
        var count = session.Tiles.Count;

        var index = session.AddTile("mine");

        Assert.Equal(count, index);
        Assert.Equal(0, session.Tiles[index].Mask.SetCount);
        Assert.Equal(count, session.Document.Tileset.Count);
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

    [Fact]
    public void RecolorEmpty_NewColor_AddsItAndColorsOnlyEmptyCells()
    {
        var session = new Session();
        session.ResizeDocument(3, 1);
        session.Document[0, 0] = new TileCell(0, 2, 2);   // empty tile
        session.Document[1, 0] = new TileCell(1, 3, 3);   // full tile, one color: no shape shown
        session.Document[2, 0] = new TileCell(1, 4, 5);   // a shape in two colors
        var count = session.Document.Palette.Count;

        var changed = session.RecolorEmpty(0x123456, only: null);

        Assert.Equal(2, changed);
        Assert.Equal(count + 1, session.Document.Palette.Count);
        Assert.Equal(new TileCell(0, (byte)count, (byte)count), session.Document[0, 0]);
        Assert.Equal(new TileCell(1, (byte)count, (byte)count), session.Document[1, 0]);
        Assert.Equal(new TileCell(1, 4, 5), session.Document[2, 0]);
    }

    [Fact]
    public void RecolorEmpty_OnlyOneOldColor_LeavesOtherEmptyCells()
    {
        var session = new Session();
        session.ResizeDocument(2, 1);
        session.Document[0, 0] = new TileCell(0, 2, 2);
        session.Document[1, 0] = new TileCell(0, 3, 3);
        var palette = session.Document.Palette;

        var changed = session.RecolorEmpty(palette[6], only: palette[2]);

        Assert.Equal(1, changed);
        Assert.Equal(new TileCell(0, 6, 6), session.Document[0, 0]);
        Assert.Equal(new TileCell(0, 3, 3), session.Document[1, 0]);
    }

    [Fact]
    public void RecolorEmpty_ThenUndo_RestoresCellsAndPalette()
    {
        var session = new Session();
        session.ResizeDocument(2, 1);
        var before = session.Document.Palette.Count;

        session.RecolorEmpty(0xABCDEF, only: null);
        session.Undo();

        Assert.Equal(before, session.Document.Palette.Count);
        Assert.Equal(default, session.Document[0, 0]);
    }

    [Fact]
    public void RecolorEmpty_NothingEmpty_ChangesNothing()
    {
        var session = new Session();
        session.ResizeDocument(1, 1);
        session.Document[0, 0] = new TileCell(1, 2, 3);
        var count = session.Document.Palette.Count;

        var changed = session.RecolorEmpty(0x123456, only: null);

        Assert.Equal(0, changed);
        Assert.Equal(count, session.Document.Palette.Count);
        Assert.Equal(new TileCell(1, 2, 3), session.Document[0, 0]);
    }

    [Fact]
    public void AdjustPalette_SavedPalette_ChangesEveryColorAndUndoesButKeepsNoConversionPalette()
    {
        var session = new Session();
        var before = session.Document.Palette.Colors.ToArray();

        session.AdjustPaletteFrom(session.Colors, new PaletteChange(Saturation: -100), checkpoint: true);
        var gray = session.Document.Palette.Colors.ToArray();
        var kept = session.KeepPalette;
        session.Undo();

        Assert.All(gray, c => Assert.InRange(ColorMath.ToOklch(c).C, 0, 0.002));
        Assert.False(kept);
        Assert.Equal(before, session.Document.Palette.Colors);
    }

    [Fact]
    public void UsePaletteFrom_PictureWithoutSource_MovesCellsToNearestNewColors()
    {
        var picture = Path.Combine(_folder, "two colors.png");
        var image = new RgbImage(4, 1, 0x101010);
        image[2, 0] = 0xF0F0F0;
        image[3, 0] = 0xF0F0F0;
        ImageFile.SavePng(image, picture);
        var session = new Session();
        session.ResizeDocument(2, 1);
        session.Document[0, 0] = new TileCell(1, 1, 0);   // light on black

        var taken = session.UsePaletteFrom(picture);

        Assert.Equal(2, taken);
        Assert.True(session.Palettes.PictureSelected);
        Assert.Equal([0x101010u, 0xF0F0F0u], session.Colors.Colors);
        var cell = session.Document[0, 0];
        Assert.Equal((0xF0F0F0u, 0x101010u), (session.Document.Palette[cell.Foreground], session.Document.Palette[cell.Background]));
        Assert.True(session.KeepPalette);
    }

    [Fact]
    public void SetColor_SavedPalette_ChangesDrawingButKeepsNoConversionPalette()
    {
        var session = new Session();

        session.SetColor(3, 0x112233);

        Assert.Equal(0x112233u, session.Document.Palette[3]);
        Assert.False(session.KeepPalette);
    }

    [Fact]
    public void ResetTiles_AfterOtherTiles_AddsBuiltInTilesAsNewTileset()
    {
        var session = new Session();
        session.UseTileset(new Tileset([new Tile("one", TileMask.Parse("###", "###", "###", "###", "###"))]));

        session.ResetTiles();

        Assert.Equal(3, session.Library.Count);
        Assert.Equal(2, session.Library.Selected);
        Assert.Equal(24, session.Tiles.Count);
        Assert.Equal("empty", session.Tiles[0].Name);
    }

    [Fact]
    public void StartWith_Library_UsesItWithoutUndoStep()
    {
        var session = new Session();
        var tiles = new Tileset([new Tile("dot", TileMask.Parse("...", ".#.", "...", "...", "..."))]);

        session.StartWith(new TilesetLibrary([tiles]));

        Assert.Same(tiles, session.Tiles);
        Assert.Same(tiles, session.Document.Tileset);
        Assert.False(session.Undo());
        Assert.False(session.IsDirty);
    }

    [Fact]
    public void UseTileset_WithoutPicture_AddsAndSelectsItAndKeepsDocument()
    {
        var session = new Session();
        var document = session.Document.Tileset;

        session.UseTileset(new Tileset([new Tile("one", TileMask.Parse("#"))]));

        Assert.Equal((2, 1), (session.Library.Count, session.Library.Selected));
        Assert.Same(document, session.Document.Tileset);
        Assert.False(session.IsDirty);
        Assert.True(session.Undo());
        Assert.Equal(1, session.Library.Count);
    }

    [Fact]
    public void UsePaletteFrom_DocumentFromPicture_KeepsTilesAndChangesOnlyColors()
    {
        var picture = Path.Combine(_folder, "picture.png");
        var image = new RgbImage(30, 50, 0x203040);
        ImageFile.SavePng(image, picture);
        var other = Path.Combine(_folder, "other.png");
        var colors = new RgbImage(2, 1, 0x101010);
        colors[1, 0] = 0xF0F0F0;
        ImageFile.SavePng(colors, other);
        var session = new Session { Columns = 2 };
        session.OpenPicture(picture);
        session.Document[0, 0] = new TileCell(7, 0, 0);   // a tile placed by hand
        var tiles = session.Document.Cells.ToArray().Select(c => c.Tile).ToArray();

        session.UsePaletteFrom(other);

        Assert.Equal(tiles, session.Document.Cells.ToArray().Select(c => c.Tile));
        Assert.Equal([0x101010u, 0xF0F0F0u], session.Colors.Colors);
        Assert.All(session.Document.Cells.ToArray(), c => Assert.Contains(session.Document.Palette[c.Background], session.Colors.Colors));
    }

    [Fact]
    public void SetOutline_RowWithoutCheckpoints_IsOneUndoStep()
    {
        var session = new Session();

        session.SetOutline(TileOutline.Hidden with { Visible = true, Width = 0.2 });
        session.SetOutline(TileOutline.Hidden with { Visible = true, Width = 0.25 }, checkpoint: false);
        session.SetOutline(TileOutline.Hidden with { Visible = true, Width = 0.3 }, checkpoint: false);
        session.Undo();

        Assert.False(session.Document.Outline.Visible);
        Assert.False(session.Undo());
    }

    [Fact]
    public void UsePaletteFrom_TwoColorsBecomeOne_GivesShapeDifferentForeground()
    {
        var picture = Path.Combine(_folder, "two colors.png");
        var image = new RgbImage(2, 1, 0x101010);
        image[1, 0] = 0xF0F0F0;
        ImageFile.SavePng(image, picture);
        var session = new Session();
        session.ResizeDocument(1, 1);
        session.Document[0, 0] = new TileCell(7, 0, 3);   // checker in #101010 on #3c3c3c: both map to the new #101010

        session.UsePaletteFrom(picture);

        var cell = session.Document[0, 0];
        Assert.Equal(7, cell.Tile);
        Assert.NotEqual(session.Document.Palette[cell.Foreground], session.Document.Palette[cell.Background]);
    }

    [Fact]
    public void Paint_RandomTiles_FillsWithMixedTilesNeverEmpty()
    {
        var session = new Session(new Random(7)) { Brush = new Brush(1, 4, 2, BrushMode.All), RandomTiles = true };

        for (var x = 0; x < 40; x++)
        {
            session.Paint(x, 0, checkpoint: false);
        }

        var cells = Enumerable.Range(0, 40).Select(x => session.Document[x, 0]).ToArray();
        Assert.All(cells, c => Assert.True(session.Document.Tileset[c.Tile].Mask.SetCount > 0));
        Assert.All(cells, c => Assert.Equal((4, 2), (c.Foreground, c.Background)));
        Assert.True(cells.Select(c => c.Tile).Distinct().Count() > 5);
    }

    [Fact]
    public void Paint_RandomTilesWithColorsMode_ChangesOnlyColors()
    {
        var session = new Session(new Random(7)) { Brush = new Brush(1, 4, 2, BrushMode.Colors), RandomTiles = true };

        session.Paint(0, 0, checkpoint: false);

        Assert.Equal(new TileCell(0, 4, 2), session.Document[0, 0]);
    }

    [Fact]
    public void Paint_RandomTilesWithOnlyEmptyTiles_UsesBrushTile()
    {
        var session = new Session(new Random(7)) { Brush = new Brush(0, 4, 2, BrushMode.All), RandomTiles = true };
        session.UseTileset(new Tileset([new Tile("empty", TileMask.Parse("...", "...", "...", "...", "..."))]));

        session.Paint(0, 0, checkpoint: false);

        Assert.Equal(new TileCell(0, 4, 2), session.Document[0, 0]);
    }

    [Fact]
    public void SetColor_FittedPicturePalette_KeepsItAsEditedNotSampled()
    {
        var picture = Path.Combine(_folder, "picture.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x203040), picture);
        var session = new Session { Columns = 2 };
        session.OpenPicture(picture);

        session.SetColor(0, 0x445566);

        Assert.True(session.KeepPalette);
        Assert.False(session.SampledPalette);
    }

    [Fact]
    public void UsePaletteFrom_Picture_MarksPaletteSampled()
    {
        var picture = Path.Combine(_folder, "colors.png");
        ImageFile.SavePng(new RgbImage(2, 1, 0x336699), picture);
        var session = new Session();

        session.UsePaletteFrom(picture);
        session.SetColor(0, 0x112233);

        Assert.True(session.SampledPalette);
    }

    [Fact]
    public void Resample_Picture_ConvertsAtNewSizeWithRowsFromPicture()
    {
        var picture = Path.Combine(_folder, "wide.png");
        ImageFile.SavePng(new RgbImage(300, 100, 0x405060), picture);
        var session = new Session { Columns = 10 };
        session.OpenPicture(picture);

        var predicted = session.RowsForColumns(20);
        session.Resample(20);

        Assert.Equal(20, session.Document.Columns);
        Assert.Equal(predicted, session.Document.Rows);
        Assert.Equal(TileConverter.RowsFor(300, 100, 20, session.Document.Tileset), session.Document.Rows);
        Assert.True(session.Undo());
        Assert.Equal(10, session.Document.Columns);
    }

    [Fact]
    public void Resample_DrawingTwiceAsWide_RepeatsEachCell()
    {
        var session = new Session();
        session.ResizeDocument(2, 1);
        session.Document[0, 0] = new TileCell(3, 1, 0);
        session.Document[1, 0] = new TileCell(5, 2, 0);

        session.Resample(4);

        Assert.Equal(4, session.Document.Columns);
        Assert.Equal(2, session.Document.Rows);
        Assert.Equal(new TileCell(3, 1, 0), session.Document[1, 1]);
        Assert.Equal(new TileCell(5, 2, 0), session.Document[2, 0]);
        Assert.Equal(new TileCell(5, 2, 0), session.Document[3, 1]);
    }

    [Fact]
    public void Resample_DrawingHalfAsWide_KeepsEveryOtherCell()
    {
        var session = new Session();
        session.ResizeDocument(4, 2);
        session.Document[2, 0] = new TileCell(6, 1, 0);

        session.Resample(2);

        Assert.Equal((2, 1), (session.Document.Columns, session.Document.Rows));
        Assert.Equal(new TileCell(6, 1, 0), session.Document[1, 0]);
    }

    [Fact]
    public void HasUnsavedEdits_PictureJustConverted_IsFalseUntilPainted()
    {
        var picture = Path.Combine(_folder, "flat.png");
        ImageFile.SavePng(new RgbImage(30, 20, 0x405060), picture);
        var session = new Session { Columns = 6, Brush = new Brush(3, 1, 0, BrushMode.All) };
        session.OpenPicture(picture);
        var afterOpen = session.HasUnsavedEdits;
        session.Resample(8);
        var afterResample = session.HasUnsavedEdits;

        session.Paint(0, 0, checkpoint: true);

        Assert.False(afterOpen);
        Assert.False(afterResample);
        Assert.True(session.IsDirty);
        Assert.True(session.HasUnsavedEdits);
    }

    [Fact]
    public void HasUnsavedEdits_EditedThenSaved_IsFalse()
    {
        var session = new Session { Brush = new Brush(3, 1, 0, BrushMode.All) };
        session.Paint(0, 0, checkpoint: true);
        var beforeSave = session.HasUnsavedEdits;

        session.SaveProject(Path.Combine(_folder, "drawing.tmonk"));

        Assert.True(beforeSave);
        Assert.False(session.HasUnsavedEdits);
    }

    [Fact]
    public void HasUnsavedEdits_UndoAfterConversion_IsTrue()
    {
        var picture = Path.Combine(_folder, "flat.png");
        ImageFile.SavePng(new RgbImage(30, 20, 0x405060), picture);
        var session = new Session { Columns = 6, Brush = new Brush(3, 1, 0, BrushMode.All) };
        session.Paint(0, 0, checkpoint: true);
        session.OpenPicture(picture);

        session.Undo();

        Assert.True(session.HasUnsavedEdits);
    }

    [Fact]
    public void CanvasColor_NewDrawing_IsColorOfEmptyCells()
    {
        var session = new Session();
        session.ResizeDocument(4, 2);

        Assert.Equal(session.Document.Palette[0], session.CanvasColor);
    }

    [Fact]
    public void CanvasColor_MostEmptyCellsInOneColor_IsThatColor()
    {
        var session = new Session();
        session.ResizeDocument(3, 1);
        session.Document[0, 0] = new TileCell(0, 2, 2);
        session.Document[1, 0] = new TileCell(0, 2, 2);

        Assert.Equal(session.Document.Palette[2], session.CanvasColor);
    }

    [Fact]
    public void SetCanvasColor_ColorUsedOnlyByEmptyCells_ChangesThatPaletteColor()
    {
        var session = new Session();
        session.ResizeDocument(2, 1);
        session.Document[0, 0] = new TileCell(1, 3, 4);
        session.Document[1, 0] = new TileCell(0, 2, 2);
        var colors = session.Document.Palette.Count;

        var changed = session.SetCanvasColor(0x123456);

        Assert.Equal(1, changed);
        Assert.Equal(colors, session.Document.Palette.Count);
        Assert.Equal(0x123456u, session.Document.Palette[2]);
        Assert.Equal(new TileCell(0, 2, 2), session.Document[1, 0]);
        Assert.Equal(0x123456u, session.CanvasColor);
    }

    [Fact]
    public void SetCanvasColor_ColorAlsoUsedByTiles_AddsColorForEmptyCellsOnly()
    {
        var session = new Session();
        session.ResizeDocument(2, 1);
        session.Document[0, 0] = new TileCell(1, 3, 0);
        session.Document[1, 0] = new TileCell(0, 0, 0);
        var colors = session.Document.Palette.Count;

        session.SetCanvasColor(0x123456);

        Assert.Equal(colors + 1, session.Document.Palette.Count);
        Assert.Equal(new TileCell(1, 3, 0), session.Document[0, 0]);
        Assert.Equal(0x123456u, session.Document.Palette[session.Document[1, 0].Background]);
        Assert.True(session.Undo());
        Assert.Equal(new TileCell(0, 0, 0), session.Document[1, 0]);
    }

    [Fact]
    public void SetCanvasColor_NoEmptyCells_ChangesNothing()
    {
        var session = new Session();
        session.ResizeDocument(1, 1);
        session.Document[0, 0] = new TileCell(1, 3, 0);
        var palette = session.Document.Palette;

        Assert.Null(session.CanvasColor);
        Assert.Equal(0, session.SetCanvasColor(0x123456));
        Assert.Same(palette, session.Document.Palette);
        Assert.Equal(new TileCell(1, 3, 0), session.Document[0, 0]);
    }

    private static readonly Tileset _dots = new([
        new Tile("dot", TileMask.Parse("...", ".#.", "...", "...", "...")),
        new Tile("bar", TileMask.Parse("...", "###", "...", "...", "...")),
    ]);

    [Fact]
    public void Paint_TileFromOtherTileset_AddsItToDocumentAndKeepsEarlierCells()
    {
        var session = new Session { Brush = new Brush(1, 3, 0, BrushMode.All) };
        session.Paint(0, 0, checkpoint: true);
        var builtInCount = session.Document.Tileset.Count;
        session.UseTileset(_dots);
        session.Brush = session.Brush with { Tile = 1 };

        session.Paint(1, 0, checkpoint: true);

        Assert.Equal(builtInCount + 1, session.Document.Tileset.Count);
        Assert.Equal(_dots[1], session.Document.Tileset[session.Document[1, 0].Tile]);
        Assert.Equal("full", session.Document.Tileset[session.Document[0, 0].Tile].Name);
    }

    [Fact]
    public void Paint_SameTileTwice_AddsItOnce()
    {
        var session = new Session { Brush = new Brush(0, 3, 0, BrushMode.All) };
        session.UseTileset(_dots);
        var count = session.Document.Tileset.Count;

        session.Paint(0, 0, checkpoint: true);
        session.Paint(1, 0, checkpoint: false);

        Assert.Equal(count + 1, session.Document.Tileset.Count);
        Assert.Equal(session.Document[0, 0].Tile, session.Document[1, 0].Tile);
    }

    [Fact]
    public void Paint_ThenUndo_RemovesAddedTile()
    {
        var session = new Session { Brush = new Brush(0, 3, 0, BrushMode.All) };
        session.UseTileset(_dots);
        var count = session.Document.Tileset.Count;
        session.Paint(0, 0, checkpoint: true);

        session.Undo();

        Assert.Equal(count, session.Document.Tileset.Count);
        Assert.Equal(2, session.Library.Count);
    }

    [Fact]
    public void Paint_TileOfOtherSize_ThrowsAndChangesNothing()
    {
        var session = new Session { Brush = new Brush(0, 3, 0, BrushMode.All) };
        session.UseTileset(new Tileset([new Tile("big", TileMask.Parse("#.#.", ".#.#", "#.#.", ".#.#"))]));

        Assert.Throws<InvalidOperationException>(() => session.Paint(0, 0, checkpoint: true));
        Assert.Equal(default, session.Document[0, 0]);
    }

    [Fact]
    public void SetTile_TileUsedInDocument_ChangesLibraryAndCellsPaintedWithIt()
    {
        var session = new Session { Brush = new Brush(0, 3, 0, BrushMode.All) };
        session.UseTileset(_dots);
        session.Paint(0, 0, checkpoint: true);
        var changed = _dots[0] with { Mask = _dots[0].Mask.With(0, 0, true) };

        session.SetTile(0, changed);

        Assert.Equal(changed, session.Tiles[0]);
        Assert.Equal(changed, session.Document.Tileset[session.Document[0, 0].Tile]);
    }

    [Fact]
    public void SetTile_NewEmptyTile_LeavesDocumentEmptyTileAlone()
    {
        var session = new Session();
        var index = session.AddTile("mine");
        var empty = session.Document.Tileset[0];

        session.SetTile(index, session.Tiles[index] with { Mask = session.Tiles[index].Mask.With(1, 1, true) });

        Assert.Equal(empty, session.Document.Tileset[0]);
    }

    [Fact]
    public void Pick_TileFromOtherTileset_SelectsThatTileset()
    {
        var session = new Session { Brush = new Brush(1, 3, 0, BrushMode.All) };
        session.UseTileset(_dots);
        session.Paint(0, 0, checkpoint: true);
        session.SelectTileset(0);

        session.Pick(0, 0);

        Assert.Equal(1, session.Library.Selected);
        Assert.Equal(1, session.Brush.Tile);
    }

    [Fact]
    public void CopyTileset_ThenDelete_UndoBringsItBack()
    {
        var session = new Session();
        session.CopyTileset();
        var copied = session.Library.Count;

        session.DeleteTileset();
        session.Undo();

        Assert.Equal(2, copied);
        Assert.Equal(2, session.Library.Count);
    }

    [Fact]
    public void SetTile_InCopyOfTileset_LeavesCellsPaintedFromOriginal()
    {
        var session = new Session { Brush = new Brush(0, 3, 0, BrushMode.All) };
        session.UseTileset(_dots);
        session.Paint(0, 0, checkpoint: true);
        session.CopyTileset();
        var changed = _dots[0] with { Mask = _dots[0].Mask.With(0, 0, true) };

        session.SetTile(0, changed);

        Assert.Equal(changed, session.Tiles[0]);
        Assert.Equal(_dots[0], session.Document.Tileset[session.Document[0, 0].Tile]);
    }

    [Fact]
    public void Paint_SameTileFromCopy_AddsSeparateTileThatEditsInCopyChange()
    {
        var session = new Session { Brush = new Brush(0, 3, 0, BrushMode.All) };
        session.UseTileset(_dots);
        session.Paint(0, 0, checkpoint: true);
        session.CopyTileset();
        session.Paint(1, 0, checkpoint: true);
        var changed = _dots[0] with { Mask = _dots[0].Mask.With(0, 0, true) };

        session.SetTile(0, changed);

        Assert.NotEqual(session.Document[0, 0].Tile, session.Document[1, 0].Tile);
        Assert.Equal(_dots[0], session.Document.Tileset[session.Document[0, 0].Tile]);
        Assert.Equal(changed, session.Document.Tileset[session.Document[1, 0].Tile]);
    }

    [Fact]
    public void SetTile_InOriginalAfterCopyPainted_LeavesCellsPaintedFromCopy()
    {
        var session = new Session { Brush = new Brush(0, 3, 0, BrushMode.All) };
        session.UseTileset(_dots);
        session.CopyTileset();
        session.Paint(0, 0, checkpoint: true);
        session.SelectTileset(1);
        session.Paint(1, 0, checkpoint: true);
        var changed = _dots[0] with { Mask = _dots[0].Mask.With(0, 0, true) };

        session.SetTile(0, changed);

        Assert.Equal(_dots[0], session.Document.Tileset[session.Document[0, 0].Tile]);
        Assert.Equal(changed, session.Document.Tileset[session.Document[1, 0].Tile]);
    }

    [Fact]
    public void Undo_AfterPaintFromCopy_CopyEditsLeaveOriginalCells()
    {
        var session = new Session { Brush = new Brush(0, 3, 0, BrushMode.All) };
        session.UseTileset(_dots);
        session.Paint(0, 0, checkpoint: true);
        session.CopyTileset();
        session.Paint(1, 0, checkpoint: true);
        session.Undo();
        var changed = _dots[0] with { Mask = _dots[0].Mask.With(0, 0, true) };

        session.SetTile(0, changed);

        Assert.Equal(_dots[0], session.Document.Tileset[session.Document[0, 0].Tile]);
    }

    [Fact]
    public void Pick_TilePaintedFromCopy_SelectsTheCopy()
    {
        var session = new Session { Brush = new Brush(1, 3, 0, BrushMode.All) };
        session.UseTileset(_dots);
        session.CopyTileset();
        session.Paint(0, 0, checkpoint: true);
        session.SelectTileset(1);

        session.Pick(0, 0);

        Assert.Equal(2, session.Library.Selected);
        Assert.Equal(1, session.Brush.Tile);
    }

    [Fact]
    public void Erase_PaintedCell_MakesItBlankInCanvasColor()
    {
        var session = new Session { Brush = new Brush(1, 3, 2, BrushMode.All) };
        session.Paint(0, 0, checkpoint: true);
        var color = session.EraseColor();

        Assert.True(session.Erase(0, 0, color, checkpoint: true));

        var cell = session.Document[0, 0];
        Assert.Equal(0, session.Document.Tileset[cell.Tile].Mask.SetCount);
        Assert.Equal(session.Document.Palette[session.Document[1, 0].Background], session.Document.Palette[cell.Background]);
        Assert.Equal(cell.Background, cell.Foreground);
    }

    [Fact]
    public void Erase_TwoCells_AddsOneBlankTileAndUndoRemovesIt()
    {
        var session = new Session { Brush = new Brush(1, 3, 0, BrushMode.All) };
        session.Paint(0, 0, checkpoint: true);
        var count = session.Document.Tileset.Count;

        session.Erase(0, 0, 0, checkpoint: true);
        session.Erase(1, 0, 0, checkpoint: false);

        Assert.Equal(count + 1, session.Document.Tileset.Count);
        Assert.Equal(session.Document[0, 0], session.Document[1, 0]);
        session.Undo();
        Assert.Equal(count, session.Document.Tileset.Count);
        Assert.Equal("full", session.Document.Tileset[session.Document[0, 0].Tile].Name);
    }

    [Fact]
    public void Erase_BlankCell_ReturnsFalse()
    {
        var session = new Session();
        session.Erase(0, 0, 0, checkpoint: true);

        Assert.False(session.Erase(0, 0, 0, checkpoint: true));
        Assert.False(session.Erase(-1, 0, 0, checkpoint: true));
    }

    [Fact]
    public void SetTile_EmptyTileOfTileset_LeavesErasedCellsBlank()
    {
        var session = new Session();
        session.Erase(0, 0, 0, checkpoint: true);
        var empty = session.Tiles[0];

        session.SetTile(0, empty with { Mask = empty.Mask.With(1, 1, true) });

        Assert.Equal(0, session.Document.Tileset[session.Document[0, 0].Tile].Mask.SetCount);
    }

    [Fact]
    public void SetColor_InCopyOfPalette_LeavesCellsPaintedFromOriginal()
    {
        var session = new Session { Brush = new Brush(1, 4, 2, BrushMode.All) };
        session.Paint(0, 0, checkpoint: true);
        var painted = session.Document.Palette[session.Document[0, 0].Foreground];
        session.CopyPalette();
        session.Paint(1, 0, checkpoint: true);

        session.SetColor(4, 0x123456);

        Assert.Equal(painted, session.Document.Palette[session.Document[0, 0].Foreground]);
        Assert.Equal(0x123456u, session.Document.Palette[session.Document[1, 0].Foreground]);
    }

    [Fact]
    public void SetColor_InOriginalAfterCopyPainted_LeavesCellsPaintedFromCopy()
    {
        var session = new Session { Brush = new Brush(1, 4, 2, BrushMode.All) };
        session.CopyPalette();
        session.Paint(1, 0, checkpoint: true);
        var painted = session.Document.Palette[session.Document[1, 0].Foreground];
        session.SelectPalette(0);

        session.SetColor(4, 0x123456);

        Assert.Equal(painted, session.Document.Palette[session.Document[1, 0].Foreground]);
    }

    [Fact]
    public void Paint_ColorsNotInDrawing_AddsThemToDrawingPalette()
    {
        var session = new Session { Brush = new Brush(1, 4, 2, BrushMode.All) };
        session.CopyPalette();
        session.SetColor(4, 0x123456);
        var count = session.Document.Palette.Count;

        session.Paint(0, 0, checkpoint: true);

        // Both brush colors are colors of the copy, which no cell was painted with yet.
        Assert.Equal(count + 2, session.Document.Palette.Count);
        Assert.Equal(0x123456u, session.Document.Palette[session.Document[0, 0].Foreground]);
    }

    [Fact]
    public void SetColor_CopyNotPaintedYet_LeavesDocumentAsSaved()
    {
        var session = new Session();
        session.CopyPalette();
        var palette = session.Document.Palette;

        session.SetColor(4, 0x123456);

        Assert.Same(palette, session.Document.Palette);
        Assert.False(session.IsDirty);
    }

    [Fact]
    public void Pick_CellPaintedFromCopy_SelectsTheCopy()
    {
        var session = new Session { Brush = new Brush(1, 4, 2, BrushMode.All) };
        session.CopyPalette();
        session.Paint(0, 0, checkpoint: true);
        session.SelectPalette(0);
        session.Brush = session.Brush with { Foreground = 0, Background = 0 };

        session.Pick(0, 0);

        Assert.Equal(1, session.Palettes.Selected);
        Assert.Equal((4, 2), (session.Brush.Foreground, session.Brush.Background));
    }

    [Fact]
    public void Undo_AfterEditInCopy_GivesPaletteAndCellsBack()
    {
        var session = new Session { Brush = new Brush(1, 4, 2, BrushMode.All) };
        session.CopyPalette();
        session.Paint(0, 0, checkpoint: true);
        var painted = session.Document.Palette[session.Document[0, 0].Foreground];
        session.SetColor(4, 0x123456);

        session.Undo();

        Assert.Equal(painted, session.Colors[4]);
        Assert.Equal(painted, session.Document.Palette[session.Document[0, 0].Foreground]);
    }

    [Fact]
    public void AdjustPalette_Copy_ChangesOnlyCellsPaintedFromIt()
    {
        var session = new Session { Brush = new Brush(1, 4, 2, BrushMode.All) };
        session.Paint(0, 0, checkpoint: true);
        var original = session.Document.Palette[session.Document[0, 0].Foreground];
        session.CopyPalette();
        session.Paint(1, 0, checkpoint: true);

        session.AdjustPaletteFrom(session.Colors, new PaletteChange(Saturation: -100), checkpoint: true);

        Assert.Equal(original, session.Document.Palette[session.Document[0, 0].Foreground]);
        Assert.InRange(ColorMath.ToOklch(session.Document.Palette[session.Document[1, 0].Foreground]).C, 0, 0.002);
    }

    [Fact]
    public void OpenPicture_Twice_KeepsOnePicturePaletteSelected()
    {
        var picture = Path.Combine(_folder, "picture.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x203040), picture);
        var session = new Session { Columns = 2, AutoFillBlanks = false };

        session.OpenPicture(picture);
        session.SelectPalette(0);
        session.Reconvert();

        Assert.Equal(2, session.Palettes.Count);
        Assert.True(session.Palettes.PictureSelected);
        Assert.Same(session.Document.Palette, session.Colors);
    }

    [Fact]
    public void PreviewSamples_NoPicture_IsNull() => Assert.Null(new Session().PreviewSamples());

    [Fact]
    public void PreviewSamples_Picture_FollowsGridAndPreprocessing()
    {
        var picture = Path.Combine(_folder, "picture.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x404040), picture);
        var session = new Session { Columns = 2 };
        session.OpenPicture(picture);

        var plain = session.PreviewSamples()!;
        session.Preprocessing = new Preprocessing(Mid: 50);
        var lighter = session.PreviewSamples()!;

        Assert.Equal(6, plain.Width);
        Assert.Equal(10, plain.Height);
        Assert.Same(lighter, session.PreviewSamples());
        Assert.True(ColorMath.ToOklch(lighter.Pixels[0]).L > ColorMath.ToOklch(plain.Pixels[0]).L);
    }

    [Fact]
    public void Reconvert_Preprocessing_ConvertsTheChangedSamples()
    {
        var picture = Path.Combine(_folder, "picture.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x404040), picture);
        var session = new Session { Columns = 2 };
        session.OpenPicture(picture);
        var before = session.Document.Palette[0];

        session.Preprocessing = new Preprocessing(Mid: 80);
        session.Reconvert();

        Assert.True(ColorMath.ToOklch(session.Document.Palette[0]).L > ColorMath.ToOklch(before).L);
    }

    [Fact]
    public void SaveProject_Preprocessing_ComesBackWithTheProject()
    {
        var path = Path.Combine(_folder, "pre.tmonk");
        var settings = new Preprocessing(Dark: 10, Sharpen: 40);
        new Session { Preprocessing = settings }.SaveProject(path);

        var opened = new Session();
        opened.OpenProject(path);

        Assert.Equal(settings, opened.Preprocessing);
    }

    [Fact]
    public void Preprocessing_ValueOutOfRange_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Session().Preprocessing = new Preprocessing(Sharpen: 120));

    [Fact]
    public void GenerateTileset_Picture_AddsAndSelectsIt()
    {
        var picture = Path.Combine(_folder, "picture.png");
        var image = new RgbImage(12, 10, 0xF0F0E0);
        for (var y = 0; y < 10; y++)
        {
            image[0, y] = 0x101010;
            image[6, y] = 0x101010;
        }

        ImageFile.SavePng(image, picture);
        var session = new Session { Columns = 4 };
        session.OpenPicture(picture);
        var sets = session.Library.Count;

        var tileset = session.GenerateTileset(8, 2);

        Assert.Equal(sets + 1, session.Library.Count);
        Assert.Same(tileset, session.Tiles);
        Assert.Contains(tileset.Tiles, tile => tile.Mask.Equals(TileMask.Parse("#..", "#..", "#..", "#..", "#..")));
        Assert.True(session.Undo());
        Assert.Equal(sets, session.Library.Count);
    }

    [Fact]
    public void GenerateTileset_NoPicture_Throws() =>
        Assert.Throws<InvalidOperationException>(() => new Session().GenerateTileset(8, 2));

    [Fact]
    public void SourceColorAt_Preprocessing_GivesThePicturesOwnColor()
    {
        var picture = Path.Combine(_folder, "picture.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x8A6A5A), picture);
        var session = new Session { Columns = 2 };
        session.OpenPicture(picture);
        session.Preprocessing = new Preprocessing(Invert: true);

        Assert.Equal(0x8A6A5Au, session.SourceColorAt(1, 2));
        Assert.Equal(0x8A6A5Au ^ 0xFFFFFF, session.PreviewSamples()![1, 2]);
        Assert.Null(session.SourceColorAt(6, 0));
    }

    [Fact]
    public void PreviewSamples_OtherSettings_UsesThemAndKeepsTheSessions()
    {
        var picture = Path.Combine(_folder, "picture.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x8A6A5A), picture);
        var session = new Session { Columns = 2 };
        session.OpenPicture(picture);
        var tried = new Preprocessing { Shifts = [new ColorShift(0x8A6A5A, 0x2050C0)] };

        var samples = session.PreviewSamples(tried)!;

        Assert.True(ColorMath.Distance(samples[0, 0], 0x2050C0) <= 12, ColorMath.ToHex(samples[0, 0]));
        Assert.True(session.Preprocessing.IsNone);
        Assert.Equal(0x8A6A5Au, session.PreviewSamples()![0, 0]);
    }

    [Fact]
    public void AdjustPalette_Contrast_SpreadsLightnessFromTheAverage()
    {
        var session = new Session();
        session.UsePalette(new Palette([0x404040, 0x808080, 0xC0C0C0]), checkpoint: true);
        static double Lightness(uint color) => ColorMath.ToOklch(color).L;
        var spread = Lightness(session.Colors[2]) - Lightness(session.Colors[0]);

        session.AdjustPaletteFrom(session.Colors, new PaletteChange(Contrast: 50), checkpoint: true);

        Assert.InRange(Lightness(session.Colors[2]) - Lightness(session.Colors[0]), (spread * 1.5) - 0.01, (spread * 1.5) + 0.01);
    }

    [Fact]
    public void AdjustPalette_Brightness_LightensMiddleAndKeepsBlackAndWhite()
    {
        var session = new Session();
        session.UsePalette(new Palette([0x000000, 0x808080, 0xFFFFFF]), checkpoint: true);

        session.AdjustPaletteFrom(session.Colors, new PaletteChange(Brightness: 50), checkpoint: true);

        Assert.Equal(0x000000u, session.Colors[0]);
        Assert.True(ColorMath.ToOklch(session.Colors[1]).L > ColorMath.ToOklch(0x808080).L);
        Assert.Equal(0xFFFFFFu, session.Colors[2]);
    }

    [Fact]
    public void Undo_AfterOpeningAnotherProject_GivesTheEarlierFileBack()
    {
        var first = Path.Combine(_folder, "first.tmonk");
        var second = Path.Combine(_folder, "second.tmonk");
        new Session { Columns = 7 }.SaveProject(first);
        new Session { Columns = 9 }.SaveProject(second);
        var session = new Session();
        session.OpenProject(first);
        session.OpenProject(second);

        session.Undo();

        Assert.Equal(first, session.ProjectPath);
        Assert.Equal(7, session.Columns);
    }

    [Fact]
    public void Undo_AfterColorsFrom_KeepsNoPaletteAnyMore()
    {
        var picture = Path.Combine(_folder, "colors.png");
        ImageFile.SavePng(new RgbImage(2, 1, 0x336699), picture);
        var session = new Session();
        session.UsePaletteFrom(picture);

        session.Undo();

        Assert.False(session.KeepPalette);
        Assert.False(session.SampledPalette);
    }

    [Fact]
    public void OpenPicture_FullPaletteLibrary_KeepsEverySavedPalette()
    {
        var picture = Path.Combine(_folder, "picture.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x404040), picture);
        var session = new Session { Columns = 2 };
        var saved = Enumerable.Range(0, PaletteLibrary.MaxSets).Select(i => new Palette([(uint)i])).ToArray();
        session.StartWith(new PaletteLibrary(saved));

        session.OpenPicture(picture);

        Assert.Equal(saved, session.Palettes.Saved);
        Assert.True(session.Palettes.PictureSelected);
    }

    [Fact]
    public void ResizeDocument_OutlineOn_KeepsTheOutline()
    {
        var session = new Session();
        session.SetOutline(session.Document.Outline with { Visible = true, Width = 0.3 });

        session.ResizeDocument(10, 4);

        Assert.True(session.Document.Outline.Visible);
        Assert.Equal(0.3, session.Document.Outline.Width);
    }

    [Fact]
    public void Resample_PictureDamagedOrGone_KeepsTheSettingsOrScalesTheDrawing()
    {
        var picture = Path.Combine(_folder, "picture.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x404040), picture);
        var session = new Session { Columns = 2 };
        session.OpenPicture(picture);
        File.WriteAllText(picture, "no picture");

        Assert.Throws<InvalidDataException>(() => session.Resample(4));
        Assert.Equal((2, 2), (session.Columns, session.Document.Columns));
        File.Delete(picture);
        session.Resample(4);

        Assert.Equal((4, 4), (session.Columns, session.Document.Columns));
        session.Undo();
        Assert.Equal((2, 2), (session.Columns, session.Document.Columns));
    }

    [Fact]
    public void Undo_TilesetCopy_LeavesTheDocumentAsSaved()
    {
        var path = Path.Combine(_folder, "saved.tmonk");
        new Session().SaveProject(path);
        var session = new Session();
        session.OpenProject(path);
        session.CopyTileset();

        session.Undo();

        Assert.False(session.IsDirty);
    }

    [Fact]
    public void Undo_TilesetDeleted_ShowsTheDeletedTilesetAgain()
    {
        var session = new Session();
        session.CopyTileset();
        session.CopyTileset();
        var deleted = session.Library.CurrentId;
        session.DeleteTileset();

        session.Undo();

        Assert.Equal(deleted, session.Library.CurrentId);
    }

    [Fact]
    public void Erase_ProjectOpenedAgain_UsesTheSavedBlankTile()
    {
        var path = Path.Combine(_folder, "erased.tmonk");
        var first = new Session();
        first.Erase(0, 0, 0, checkpoint: true);
        first.SaveProject(path);
        var session = new Session();
        session.OpenProject(path);
        var tiles = session.Document.Tileset.Count;

        session.Erase(1, 0, 0, checkpoint: true);

        Assert.Equal(tiles, session.Document.Tileset.Count);
    }

    [Fact]
    public void SetTile_TileNotInDrawing_LeavesTheDocumentAsSaved()
    {
        var path = Path.Combine(_folder, "saved.tmonk");
        new Session().SaveProject(path);
        var session = new Session();
        session.OpenProject(path);
        var index = session.AddTile("new");
        var tile = session.Tiles[index];

        session.SetTile(index, tile with { Mask = tile.Mask.With(0, 0, true) });

        Assert.False(session.IsDirty);
    }

    [Fact]
    public void DeletePalette_PicturePalette_KeepsNoPaletteAnyMore()
    {
        var picture = Path.Combine(_folder, "colors.png");
        ImageFile.SavePng(new RgbImage(2, 1, 0x336699), picture);
        var session = new Session();
        session.UsePaletteFrom(picture);

        session.DeletePalette();

        Assert.False(session.KeepPalette);
        Assert.False(session.SampledPalette);
    }

    [Fact]
    public void OpenProject_WithoutConversion_TakesTheGridOfItsDrawing()
    {
        var path = Path.Combine(_folder, "drawing.tmonk");
        ProjectFile.Save(new TileProject(new TileDocument(new Session().Tiles, new Palette([0x000000]), 12, 7)), path);
        var session = new Session { Columns = 99, PaletteSize = 5, Preprocessing = new Preprocessing(Dark: 20) };

        session.OpenProject(path);

        Assert.Equal(12, session.Columns);
        Assert.Equal(32, session.PaletteSize);
        Assert.True(session.Preprocessing.IsNone);
    }

    [Fact]
    public void Paint_EraseBrush_PaintsNothing()
    {
        var session = new Session();
        session.Brush = session.Brush with { Mode = BrushMode.Erase };

        Assert.False(session.Paint(0, 0, checkpoint: true));
        Assert.False(session.Undo());
    }

    [Fact]
    public void Paint_RandomTilesWithTileCount_UsesOnlyTheFirstTiles()
    {
        var session = new Session(new Random(7)) { Brush = new Brush(1, 4, 2, BrushMode.All), RandomTiles = true, TileCount = 4 };
        var allowed = session.Tiles.Tiles.Take(4).ToHashSet();

        for (var x = 0; x < 40; x++)
        {
            session.Paint(x, 0, checkpoint: false);
        }

        Assert.All(Enumerable.Range(0, 40), x => Assert.Contains(session.Document.Tileset[session.Document[x, 0].Tile], allowed));
    }

    [Fact]
    public void UsedTiles_TileCountAboveTheTileset_IsAllTiles()
    {
        var session = new Session { TileCount = 200 };

        Assert.Equal(session.Tiles.Count, session.UsedTiles);
    }

    [Fact]
    public void TileCount_Zero_ThrowsArgumentOutOfRange() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Session { TileCount = 0 });

    [Fact]
    public void SaveProject_TileCount_ComesBackWhenOpened()
    {
        var session = new Session { TileCount = 8 };
        var path = Path.Combine(_folder, "count.tmonk");
        session.SaveProject(path);

        var opened = new Session();
        opened.OpenProject(path);

        Assert.Equal(8, opened.TileCount);
    }

    [Fact]
    public void AddTile_TileFromAnotherTileset_AddsACopyAndMakesItTheBrushTile()
    {
        var session = new Session();
        var count = session.Tiles.Count;
        var tile = new Tile("other", TileMask.Parse("#..", ".#.", "..#", ".#.", "#.."));

        var index = session.AddTile(tile);

        Assert.Equal(count, index);
        Assert.Equal(tile, session.Tiles[index]);
        Assert.Equal(index, session.Brush.Tile);
    }

    [Fact]
    public void AddTile_Tile_LeavesTheDrawingUnchanged()
    {
        var session = new Session();

        session.AddTile(new Tile("other", TileMask.Parse("#..", ".#.", "..#", ".#.", "#..")));

        Assert.False(session.IsDirty);
    }

    [Fact]
    public void AddTile_Undo_TakesTheTileAway()
    {
        var session = new Session();
        var count = session.Tiles.Count;
        session.AddTile(new Tile("other", TileMask.Parse("#..", ".#.", "..#", ".#.", "#..")));

        session.Undo();

        Assert.Equal(count, session.Tiles.Count);
    }

    [Fact]
    public void AddTile_OtherSize_ThrowsInvalidOperation()
    {
        var session = new Session();

        Assert.Throws<InvalidOperationException>(() => session.AddTile(new Tile("small", TileMask.Parse("##", "##"))));
    }

    [Fact]
    public void DeleteTile_TileBeforeTheBrush_KeepsTheBrushOnItsTile()
    {
        var session = new Session { Brush = new Brush(5, 1, 0, BrushMode.All) };
        var brushTile = session.Tiles[5];

        session.DeleteTile(2);

        Assert.Same(brushTile, session.Tiles[session.Brush.Tile]);
    }

    [Fact]
    public void DeleteTile_PaintedTile_LeavesTheDrawingAlone()
    {
        var session = new Session { Brush = new Brush(7, 1, 0, BrushMode.All) };
        session.Paint(0, 0, checkpoint: true);
        var painted = session.Document.Tileset[session.Document[0, 0].Tile];

        session.DeleteTile(7);

        Assert.Equal(painted, session.Document.Tileset[session.Document[0, 0].Tile]);
        Assert.DoesNotContain(painted, session.Tiles.Tiles);
    }

    [Theory]
    [InlineData(5, 1, 6, 4)]
    [InlineData(5, 5, 1, 1)]
    [InlineData(3, 6, 0, 4)]
    [InlineData(2, 6, 3, 2)]
    public void MoveTile_Tile_BrushStaysOnItsTile(int brush, int from, int to, int expectedBrush)
    {
        var session = new Session { Brush = new Brush(brush, 1, 0, BrushMode.All) };
        var brushTile = session.Tiles[brush];

        session.MoveTile(from, to);

        Assert.Equal(expectedBrush, session.Brush.Tile);
        Assert.Same(brushTile, session.Tiles[session.Brush.Tile]);
    }

    [Fact]
    public void DuplicateTile_Tile_PutsANamedCopyRightAfterItAndSelectsIt()
    {
        var session = new Session();
        var count = session.Tiles.Count;
        var original = session.Tiles[3];
        var next = session.Tiles[4];

        var copy = session.DuplicateTile(3);

        Assert.Equal(4, copy);
        Assert.Equal(count + 1, session.Tiles.Count);
        Assert.Equal(original.Mask, session.Tiles[4].Mask);
        Assert.Equal($"{original.Name} copy", session.Tiles[4].Name);
        Assert.Same(next, session.Tiles[5]);
        Assert.Equal(4, session.Brush.Tile);
        Assert.False(session.IsDirty);
    }

    [Fact]
    public void AddTile_TileAlreadyInTheTileset_EditingTheCopyLeavesCellsOfTheOriginal()
    {
        var session = new Session { Brush = new Brush(3, 1, 0, BrushMode.All) };
        session.Paint(0, 0, checkpoint: true);
        var painted = session.Document.Tileset[session.Document[0, 0].Tile];

        var copy = session.AddTile(session.Tiles[3]);
        session.SetTile(copy, session.Tiles[copy] with { Mask = session.Tiles[copy].Mask.Invert() });

        Assert.Equal(painted, session.Document.Tileset[session.Document[0, 0].Tile]);
    }

    [Fact]
    public void AddTile_NameInTheTileset_GetsANumberAdded()
    {
        var session = new Session();
        var name = session.Tiles[3].Name;

        var first = session.AddTile(session.Tiles[3]);
        var second = session.AddTile(session.Tiles[3]);

        Assert.Equal($"{name} 2", session.Tiles[first].Name);
        Assert.Equal($"{name} 3", session.Tiles[second].Name);
    }

    [Fact]
    public void AddTileByName_NameInTheTileset_GetsANumberAdded()
    {
        var session = new Session();
        session.AddTile("mine");

        var index = session.AddTile("mine");

        Assert.Equal("mine 2", session.Tiles[index].Name);
    }

    [Fact]
    public void DuplicateTile_Twice_GivesEachCopyAnotherName()
    {
        var session = new Session();
        var name = session.Tiles[3].Name;

        session.DuplicateTile(3);
        session.DuplicateTile(3);

        Assert.Equal($"{name} copy", session.Tiles[5].Name);
        Assert.Equal($"{name} copy 2", session.Tiles[4].Name);
    }

    [Fact]
    public void Undo_AfterOpeningAProject_BringsTheTileCountBack()
    {
        var other = new Session { TileCount = 8 };
        var path = Path.Combine(_folder, "eight.tmonk");
        other.SaveProject(path);
        var session = new Session();

        session.OpenProject(path);
        session.Undo();

        Assert.Null(session.TileCount);
    }

    [Fact]
    public void SetTileCount_NewCount_MarksTheProjectChanged()
    {
        var session = new Session();

        session.SetTileCount(8);

        Assert.Equal(8, session.TileCount);
        Assert.True(session.IsDirty);
    }

    [Fact]
    public void SetTileCount_SameCount_LeavesTheProjectUnchanged()
    {
        var session = new Session();

        session.SetTileCount(null);

        Assert.False(session.IsDirty);
    }

    [Fact]
    public void DeleteTile_BrushOnTheLastTile_MovesToTheNewLastTile()
    {
        var session = new Session();
        var last = session.Tiles.Count - 1;
        session.Brush = session.Brush with { Tile = last };

        session.DeleteTile(last);

        Assert.Equal(last - 1, session.Brush.Tile);
    }

    [Fact]
    public void DeleteTile_Undo_BringsTheTileBackAndLeavesTheDrawingUnchanged()
    {
        var session = new Session();
        var tile = session.Tiles[4];
        session.DeleteTile(4);

        session.Undo();

        Assert.Equal(tile, session.Tiles[4]);
        Assert.False(session.IsDirty);
    }

    [Fact]
    public void AddTile_FullTileset_ThrowsInvalidOperation()
    {
        var session = FullTileset();

        Assert.Throws<InvalidOperationException>(() => session.AddTile(new Tile("more", TileMask.Parse("."))));
    }

    [Fact]
    public void DuplicateTile_FullTileset_ThrowsInvalidOperation()
    {
        var session = FullTileset();

        Assert.Throws<InvalidOperationException>(() => session.DuplicateTile(0));
    }

    [Fact]
    public void MoveTile_SameIndex_AddsNoUndoStep()
    {
        var session = new Session();

        session.MoveTile(3, 3);

        Assert.False(session.Undo());
    }

    [Fact]
    public void OpenProject_DrawingWithoutPicture_ClearsTheTileCount()
    {
        var path = Path.Combine(_folder, "drawing.tmonk");
        new Session().SaveProject(path);
        var session = new Session { TileCount = 8 };

        session.OpenProject(path);

        Assert.Null(session.TileCount);
    }

    // A session whose tileset holds as many tiles as a tileset can.
    private static Session FullTileset()
    {
        var session = new Session();
        var tiles = Enumerable.Range(0, Tileset.MaxTiles).Select(i => new Tile($"t{i}", TileMask.Parse(i % 2 == 0 ? "#" : ".")));
        session.StartWith(new TilesetLibrary([new Tileset(tiles)]));
        return session;
    }

    [Fact]
    public void OpenPicture_AfterAPaletteKept_FitsAPaletteFromTheNewPicture()
    {
        var first = Path.Combine(_folder, "blue.png");
        var second = Path.Combine(_folder, "red.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x203080), first);
        ImageFile.SavePng(new RgbImage(6, 10, 0xC02010), second);
        var session = new Session { Columns = 2 };
        session.OpenPicture(first);
        session.SetColor(0, 0x445566);

        session.OpenPicture(second);

        Assert.False(session.KeepPalette);
        Assert.Contains(0xC02010u, session.Document.Palette.Colors);
        Assert.DoesNotContain(0x445566u, session.Document.Palette.Colors);
    }

    [Fact]
    public void OpenPicture_AfterColorsFrom_IsNoLongerSampled()
    {
        var colors = Path.Combine(_folder, "colors.png");
        var picture = Path.Combine(_folder, "picture.png");
        ImageFile.SavePng(new RgbImage(2, 1, 0x336699), colors);
        ImageFile.SavePng(new RgbImage(6, 10, 0xC02010), picture);
        var session = new Session { Columns = 2 };
        session.UsePaletteFrom(colors);

        session.OpenPicture(picture);

        Assert.False(session.SampledPalette);
        Assert.Contains(0xC02010u, session.Document.Palette.Colors);
    }

    [Fact]
    public void Reconvert_PaletteKept_StillUsesIt()
    {
        var picture = Path.Combine(_folder, "picture.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x203080), picture);
        var session = new Session { Columns = 2 };
        session.OpenPicture(picture);
        session.SetColor(0, 0x445566);

        session.Reconvert();

        Assert.True(session.KeepPalette);
        Assert.Contains(0x445566u, session.Document.Palette.Colors);
    }

    [Fact]
    public void Undo_AfterOpeningAPicture_BringsTheKeptPaletteBack()
    {
        var first = Path.Combine(_folder, "blue.png");
        var second = Path.Combine(_folder, "red.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x203080), first);
        ImageFile.SavePng(new RgbImage(6, 10, 0xC02010), second);
        var session = new Session { Columns = 2 };
        session.OpenPicture(first);
        session.SetColor(0, 0x445566);
        session.OpenPicture(second);

        session.Undo();

        Assert.True(session.KeepPalette);
        Assert.Contains(0x445566u, session.Document.Palette.Colors);
    }

    [Fact]
    public void Clear_AfterAConvertedAndPaintedPicture_StartsWithAnEmptyDrawing()
    {
        var picture = Path.Combine(_folder, "blue.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x203080), picture);
        var session = new Session { Columns = 2, TileCount = 8, RandomTiles = true, AutoFillBlanks = false };
        session.OpenPicture(picture);
        session.SetColor(0, 0x445566);
        session.Preprocessing = session.Preprocessing with { Dark = 20 };

        session.Clear();

        Assert.Equal((80, 30), (session.Document.Columns, session.Document.Rows));
        Assert.Null(session.SourceImage);
        Assert.Null(session.ProjectPath);
        Assert.Null(session.Palettes.Picture);
        Assert.Null(session.TileCount);
        Assert.False(session.KeepPalette);
        Assert.False(session.RandomTiles);
        Assert.True(session.AutoFillBlanks);
        Assert.False(session.IsDirty);
        Assert.Equal(120, session.Columns);
        Assert.Equal(default, session.Preprocessing);
        Assert.Equal(session.Colors, session.Document.Palette);
    }

    [Fact]
    public void Undo_AfterClear_BringsThePictureBack()
    {
        var picture = Path.Combine(_folder, "blue.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x203080), picture);
        var session = new Session { Columns = 2 };
        session.OpenPicture(picture);
        session.Clear();
        session.Undo();

        Assert.Equal((2, 2), (session.Document.Columns, session.Document.Rows));
        Assert.Equal(Path.GetFullPath(picture), session.SourceImage);
        Assert.NotNull(session.Palettes.Picture);
    }

    [Fact]
    public void AddLetters_AddsSpaceLettersAndDigitsAsANewTileset()
    {
        var session = new Session();

        session.AddLetters();

        Assert.Equal(2, session.Library.Count);
        Assert.Equal(37, session.Tiles.Count);
        Assert.Equal("space", session.Tiles[0].Name);
        Assert.Equal(0, session.Tiles[0].Mask.SetCount);
        Assert.Equal(["A", "Z", "0", "9"], [session.Tiles[1].Name, session.Tiles[26].Name, session.Tiles[27].Name, session.Tiles[36].Name]);
    }

    [Fact]
    public void AddLetters_EveryShapeDiffersFromTheOthersAndTheirInverses()
    {
        var session = new Session();

        session.AddLetters();

        var masks = session.Tiles.Tiles.Select(tile => tile.Mask).ToList();
        for (var a = 0; a < masks.Count; a++)
        {
            for (var b = a + 1; b < masks.Count; b++)
            {
                Assert.NotEqual(masks[a], masks[b]);
                Assert.NotEqual(masks[a], masks[b].Invert());
            }
        }
    }

    [Fact]
    public void FillBlanks_NewDrawing_GivesEveryEmptyCellAShapeInAShadeOfItsColor()
    {
        var session = new Session(new Random(1));
        session.Paint(3, 2, checkpoint: true);
        var painted = session.Document[3, 2];
        var color = session.CanvasColor!.Value;

        var filled = session.FillBlanks();

        Assert.Equal((80 * 30) - 1, filled);
        Assert.Equal(painted, session.Document[3, 2]);
        Assert.Null(session.CanvasColor);
        var palette = session.Document.Palette;
        var others = session.Document.Cells.ToArray().Where(cell => cell != painted).ToList();
        Assert.All(others, cell => Assert.Equal((color, ColorMath.Shade(color)), (palette[cell.Background], palette[cell.Foreground])));
        Assert.All(others, cell => Assert.InRange(session.Document.Tileset[cell.Tile].Mask.SetCount, 1, 14));
        Assert.True(others.Select(cell => cell.Tile).Distinct().Count() > 10);
    }

    [Fact]
    public void FillBlanks_Undone_BringsTheEmptyCellsBack()
    {
        var session = new Session(new Random(1));
        var color = session.CanvasColor;
        var colors = session.Document.Palette.Count;

        session.FillBlanks();
        session.Undo();

        Assert.Equal(color, session.CanvasColor);
        Assert.Equal(colors, session.Document.Palette.Count);
    }

    [Fact]
    public void FillBlanks_Again_ChangesNothing()
    {
        var session = new Session(new Random(1));
        session.FillBlanks();

        Assert.Equal(0, session.FillBlanks());
        Assert.Equal(17, session.Document.Palette.Count);
    }

    [Fact]
    public void FillBlanks_TilesLimited_UsesOnlyThose()
    {
        var session = new Session(new Random(1)) { TileCount = 3 };

        session.FillBlanks();

        // Tile 0 is empty and tile 1 full, so only tile 2 has a shape.
        Assert.All(session.Document.Cells.ToArray(), cell => Assert.Equal("upper", session.Document.Tileset[cell.Tile].Name));
    }

    [Fact]
    public void FillBlanks_NoTileWithAShape_IsRefusedAndChangesNothing()
    {
        var session = new Session(new Random(1)) { TileCount = 2 };

        Assert.Throws<InvalidOperationException>(() => session.FillBlanks());
        Assert.False(session.IsDirty);
        Assert.False(session.Undo());
    }

    [Fact]
    public void SetColor_AfterFillBlanks_MovesTheShadeAlong()
    {
        var session = new Session(new Random(1));
        session.FillBlanks();
        var preview = session.DocumentPaletteWith(0, 0x204060);

        session.SetColor(0, 0x204060);

        var cell = session.Document[0, 0];
        Assert.Equal(0x204060u, session.Document.Palette[cell.Background]);
        Assert.Equal(ColorMath.Shade(0x204060), session.Document.Palette[cell.Foreground]);
        Assert.Equal(session.Document.Palette.Colors, preview.Colors);
    }

    [Fact]
    public void UsePaletteFrom_AfterFillBlanks_KeepsTheShadeOfTheNewColor()
    {
        var picture = Path.Combine(_folder, "blue.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x203080), picture);
        var session = new Session(new Random(1));
        session.FillBlanks();

        session.UsePaletteFrom(picture);

        var cell = session.Document[0, 0];
        var background = session.Document.Palette[cell.Background];
        Assert.Equal(session.Colors[0], background);
        Assert.Equal(ColorMath.Shade(background), session.Document.Palette[cell.Foreground]);
    }

    [Fact]
    public void FillBlanks_NoRoomForAShade_UsesAColorTheDrawingHas()
    {
        var session = new Session(new Random(1));
        session.StartWith(new PaletteLibrary([new Palette(Enumerable.Range(0, Session.MaxColors).Select(i => (uint)(i * 0x010101)))]));

        session.FillBlanks();

        var cell = session.Document[0, 0];
        Assert.Equal(Session.MaxColors, session.Document.Palette.Count);
        Assert.NotEqual(session.Document.Palette[cell.Background], session.Document.Palette[cell.Foreground]);
    }

    [Fact]
    public void OpenPicture_AtStart_FillsTheEmptyCellsInTheSameUndoStep()
    {
        var session = new Session(new Random(1)) { Columns = 2 };

        session.OpenPicture(FlatPicture());

        Assert.Null(session.CanvasColor);
        Assert.False(session.HasUnsavedEdits);
        Assert.Equal(1, session.Colors.Count);
        Assert.Equal(1, session.DocumentColorCount);
        Assert.Equal(2, session.Document.Palette.Count);
        Assert.True(session.Undo());
        Assert.Null(session.SourceImage);
        Assert.False(session.Undo());
    }

    [Fact]
    public void Reconvert_AutoFillOff_LeavesTheCellsEmpty()
    {
        var session = new Session(new Random(1)) { Columns = 2 };
        session.OpenPicture(FlatPicture());

        session.AutoFillBlanks = false;
        session.Reconvert();

        Assert.Equal(0x203080u, session.CanvasColor);
    }

    [Fact]
    public void OpenPicture_NoTileWithAShape_LeavesTheCellsEmpty()
    {
        var session = new Session(new Random(1)) { Columns = 2, TileCount = 2 };

        session.OpenPicture(FlatPicture());

        Assert.Equal(0x203080u, session.CanvasColor);
    }

    [Fact]
    public void OpenProject_WithFilledCells_KeepsTheShadesOutOfThePalette()
    {
        var project = Path.Combine(_folder, "filled.tmonk");
        var saved = new Session(new Random(1)) { Columns = 2 };
        saved.OpenPicture(FlatPicture());
        saved.SaveProject(project);
        var session = new Session();

        session.OpenProject(project);
        session.SetColor(0, 0x804020);

        Assert.Equal(1, session.Colors.Count);
        var cell = session.Document[0, 0];
        Assert.Equal(0x804020u, session.Document.Palette[cell.Background]);
        Assert.Equal(ColorMath.Shade(0x804020), session.Document.Palette[cell.Foreground]);
    }

    [Fact]
    public void UsePaletteFrom_ProjectWithFilledCells_TakesNoShades()
    {
        var project = Path.Combine(_folder, "filled.tmonk");
        var saved = new Session(new Random(1)) { Columns = 2 };
        saved.OpenPicture(FlatPicture());
        saved.SaveProject(project);

        Assert.Equal(1, new Session().UsePaletteFrom(project));
    }

    private string FlatPicture()
    {
        var picture = Path.Combine(_folder, "flat.png");
        ImageFile.SavePng(new RgbImage(6, 10, 0x203080), picture);
        return picture;
    }

    [Fact]
    public void SetShadeOffset_FilledDrawing_ChangesTheShadesAndKeepsTheTiles()
    {
        var session = new Session(new Random(1));
        session.FillBlanks();
        var cells = session.Document.Cells.ToArray();
        var color = session.Document.Palette[cells[0].Background];

        session.SetShadeOffset(8);
        session.SetShadeOffset(9, checkpoint: false);

        Assert.Equal(cells, session.Document.Cells.ToArray());
        Assert.Equal(ColorMath.Shade(color, 9), session.Document.Palette[cells[0].Foreground]);
        session.Undo();
        Assert.Equal(3, session.ShadeOffset);
        Assert.Equal(ColorMath.Shade(color), session.Document.Palette[cells[0].Foreground]);
    }

    [Fact]
    public void SetShadeOffset_FilledCanvasColor_ChangesTheShade()
    {
        // A canvas color belongs to no palette, so its shade does not either.
        var session = new Session(new Random(1));
        session.SetCanvasColor(0x335577);
        session.FillBlanks();

        session.SetShadeOffset(6);

        var cell = session.Document[0, 0];
        Assert.Equal(0x335577u, session.Document.Palette[cell.Background]);
        Assert.Equal(ColorMath.Shade(0x335577, 6), session.Document.Palette[cell.Foreground]);
    }

    [Fact]
    public void SetShadeOffset_PictureJustConverted_HasNothingToLoseAndIsUsedAgain()
    {
        var session = new Session(new Random(1)) { Columns = 2 };
        session.OpenPicture(FlatPicture());

        session.SetShadeOffset(6);
        Assert.False(session.HasUnsavedEdits);
        session.Reconvert();

        Assert.Equal(ColorMath.Shade(0x203080, 6), session.Document.Palette[session.Document[0, 0].Foreground]);
    }

    [Fact]
    public void OpenProject_OtherShadeOffset_KeepsItAndTheShadesOutOfThePalette()
    {
        var project = Path.Combine(_folder, "offset.tmonk");
        var saved = new Session(new Random(1)) { Columns = 2 };
        saved.OpenPicture(FlatPicture());
        saved.SetShadeOffset(0.1 + 0.2);
        saved.SaveProject(project);
        var session = new Session();

        session.OpenProject(project);

        Assert.Equal(0.3, session.ShadeOffset);
        Assert.Equal(1, session.Colors.Count);
    }

    [Fact]
    public void Reconvert_WithPixels_KeepsThemAndOpeningAnotherPictureDoesNot()
    {
        var session = new Session(new Random(1)) { Columns = 2 };
        session.OpenPicture(FlatPicture());
        session.Document.Pixels = session.Document.Pixels.With([(2, 3, 0xFF0000u), (5, 9, 0x00FF00u)]);

        session.Reconvert();
        Assert.Equal(0x00FF00u, session.Document.Pixels[5, 9]);

        session.Resample(1);
        Assert.Equal([new PixelRun(2, 3, 1, 0xFF0000)], session.Document.Pixels.Runs());
        session.Undo();
        Assert.Equal(2, session.Document.Pixels.Runs().Count());

        session.OpenPicture(FlatPicture());
        Assert.True(session.Document.Pixels.IsEmpty);
    }

    [Fact]
    public void Resample_DrawingWithPixels_KeepsTheirPlaceAndClearRemovesThem()
    {
        var session = new Session(new Random(1));
        session.Document.Pixels = session.Document.Pixels.With([(10, 10, 0xFF0000u)]);

        session.Resample(160);
        Assert.Equal([new PixelRun(10, 10, 1, 0xFF0000)], session.Document.Pixels.Runs());

        session.Clear();
        Assert.True(session.Document.Pixels.IsEmpty);
    }

    [Fact]
    public void Reconvert_SamePictureAgain_KeepsTheOutline()
    {
        var session = new Session(new Random(1)) { Columns = 2 };
        session.OpenPicture(FlatPicture());
        var outline = new TileOutline { Visible = true, Color = 0x804020, Width = 0.3 };
        session.SetOutline(outline);

        Assert.False(session.HasUnsavedEdits);
        session.Reconvert();
        Assert.Equal(outline, session.Document.Outline);

        session.Resample(1);
        Assert.Equal(outline, session.Document.Outline);

        session.ResetTiles();
        Assert.Equal(outline, session.Document.Outline);
    }

    [Fact]
    public void DrawPixels_Stroke_IsOneUndoStepAndShowsAHiddenLayer()
    {
        var session = new Session(new Random(1));
        session.ShowPixels(false);

        Assert.True(session.DrawPixels([(1, 1), (2, 1)], 0xFF0000, checkpoint: true));
        Assert.True(session.DrawPixels([(3, 1)], 0xFF0000, checkpoint: false));

        Assert.True(session.Document.PixelsVisible);
        Assert.Equal([new PixelRun(1, 1, 3, 0xFF0000)], session.Document.Pixels.Runs());
        session.Undo();
        Assert.True(session.Document.Pixels.IsEmpty);
        Assert.False(session.Document.PixelsVisible);
    }

    [Fact]
    public void DrawPixels_NothingChanges_TakesNoUndoStep()
    {
        var session = new Session(new Random(1));

        Assert.False(session.DrawPixels([(1, 1), (-5, 0)], null, checkpoint: true));

        Assert.False(session.IsDirty);
        Assert.False(session.Undo());
    }

    [Fact]
    public void DrawPixels_PictureJustConverted_IsNoEditForConvertingButIsForClear()
    {
        var session = new Session(new Random(1)) { Columns = 2 };
        session.OpenPicture(FlatPicture());

        session.DrawPixels([(1, 1)], 0xFF0000, checkpoint: true);

        Assert.False(session.HasUnsavedEdits);
        Assert.True(session.HasUnsavedPixels);
    }

    [Fact]
    public void ColorAt_PixelOverATile_IsThePixelUntilItIsErasedOrHidden()
    {
        var session = new Session(new Random(1));
        session.Paint(0, 0, checkpoint: true);
        var tile = session.ColorAt(1, 1);
        session.DrawPixels([(1, 1)], 0x123456, checkpoint: true);

        Assert.Equal(session.Colors[1], tile);
        Assert.Equal(0x123456u, session.ColorAt(1, 1));
        session.ShowPixels(false);
        Assert.Equal(tile, session.ColorAt(1, 1));
        session.DrawPixels([(1, 1)], null, checkpoint: true);
        Assert.Equal(tile, session.ColorAt(1, 1));
        Assert.Null(session.ColorAt(-1, 0));
        Assert.Null(session.ColorAt(80 * 3, 0));
    }

    [Fact]
    public void FillPixels_InsideAClosedLineOnTexturedTiles_StopsAtTheLineOnly()
    {
        var session = new Session(new Random(1));
        session.FillBlanks();
        session.SetPixelColor(0x112233);
        var line = Enumerable.Range(0, 6).SelectMany(i => new[] { (10 + i, 10), (10 + i, 15), (10, 10 + i), (15, 10 + i) });
        session.DrawPixels(line, 0xFF0000, checkpoint: true);

        var filled = session.FillPixels(12, 12);

        Assert.Equal(16, filled);
        Assert.Equal(0x112233u, session.ColorAt(14, 14));
        Assert.Equal(0xFF0000u, session.ColorAt(15, 14));
        Assert.Null(session.Document.Pixels[9, 12]);
        Assert.Equal(0, session.FillPixels(12, 12));
        session.Undo();
        Assert.Null(session.Document.Pixels[12, 12]);
    }

    [Fact]
    public void FillPixels_ShapeWithBays_FillsItAll()
    {
        // A comb: teeth that hang from one row, so the fill has to turn down and up again.
        var session = new Session(new Random(1));
        session.SetPixelColor(0x112233);
        var comb = Enumerable.Range(0, 9).Select(x => (20 + x, 20)).Concat(
            from tooth in Enumerable.Range(0, 5) from y in Enumerable.Range(1, 7) select (20 + (tooth * 2), 20 + y)).ToList();
        session.DrawPixels(comb, 0xFF0000, checkpoint: true);

        Assert.Equal(comb.Count, session.FillPixels(28, 27));
        Assert.All(comb, at => Assert.Equal(0x112233u, session.ColorAt(at.Item1, at.Item2)));
    }

    [Fact]
    public void FillPixels_EmptyDrawing_FillsEveryPixel()
    {
        var session = new Session(new Random(1));
        session.SetPixelColor(0x112233);

        Assert.Equal(80 * 3 * 30 * 5, session.FillPixels(0, 0));
    }

    [Fact]
    public void PickPixel_ColorOfThePalette_IsTheForegroundAndAnotherIsKeptApart()
    {
        var session = new Session(new Random(1));
        session.DrawPixels([(1, 1)], session.Colors[5], checkpoint: true);
        session.DrawPixels([(2, 1)], 0x123457, checkpoint: true);

        session.PickPixel(1, 1);
        Assert.Equal(5, session.Brush.Foreground);
        Assert.Null(session.OtherPixelColor);

        session.PickPixel(2, 1);
        Assert.Equal(5, session.Brush.Foreground);
        Assert.Equal(0x123457u, session.PixelColor);

        session.Brush = session.Brush with { Foreground = 3 };
        Assert.Equal(session.Colors[3], session.PixelColor);
    }

    [Fact]
    public void ClearPixels_WithPixels_RemovesThemInOneUndoStep()
    {
        var session = new Session(new Random(1));
        Assert.False(session.ClearPixels());
        session.DrawPixels([(1, 1)], 0xFF0000, checkpoint: true);

        Assert.True(session.ClearPixels());

        Assert.True(session.Document.Pixels.IsEmpty);
        session.Undo();
        Assert.Equal(0xFF0000u, session.Document.Pixels[1, 1]);
    }

    [Fact]
    public void ResampleCutsPixels_UnsavedPixelOutsideASmallerGrid_IsTrue()
    {
        var session = new Session(new Random(1));
        session.DrawPixels([(100, 5)], 0xFF0000, checkpoint: true);

        Assert.True(session.ResampleCutsPixels(30));
        Assert.False(session.ResampleCutsPixels(60));
        Assert.False(session.ResampleCutsPixels(160));
        session.SaveProject(Path.Combine(_folder, "cut.tmonk"));
        Assert.False(session.ResampleCutsPixels(30));
    }

    [Fact]
    public void DrawPixels_Stamp_IsOneUndoStepAndCutOffAtTheEdge()
    {
        var session = new Session(new Random(1));
        var stamp = new PixelStamp(2, 2, [0xFF0000u, null, 0x00FF00u, 0x0000FFu]);

        Assert.True(session.DrawPixels(stamp.At(-1, 0), checkpoint: true));

        Assert.Equal([new PixelRun(0, 1, 1, 0x0000FF)], session.Document.Pixels.Runs());
        Assert.True(session.Undo());
        Assert.False(session.Undo());
    }

    [Fact]
    public void Frame_NothingChosen_IsInTheMiddleAndFullOfTheDrawing()
    {
        // 80 x 30 cells are 240 x 150 tile pixels: 1280 x 640 needs a scale of 6 to lie within them.
        var session = new Session(new Random(1));

        var frame = session.Frame;

        Assert.Equal((1280, 640, 6), (frame.Width, frame.Height, frame.Scale));
        Assert.True(frame.X >= 0 && frame.X + frame.TilePixelsWide <= 240);
        Assert.True(frame.Y >= 0 && frame.Y + frame.TilePixelsHigh <= 150);
        Assert.InRange(frame.X - (240 - frame.X - frame.TilePixelsWide), -1, 1);
        Assert.False(session.IsDirty);
    }

    [Fact]
    public void SetFrame_FarOutside_KeepsAPartOfTheDrawingInIt()
    {
        var session = new Session(new Random(1));

        session.SetFrame(session.Frame with { X = 5000, Y = -5000 });

        Assert.Equal(239, session.Frame.X);
        Assert.Equal(-106, session.Frame.Y);
        Assert.NotNull(PngExporter.Render(session.Document, session.Frame.ToOptions()));
        session.CenterFrame();
        Assert.Equal((13, 21), (session.Frame.X, session.Frame.Y));
    }

    [Fact]
    public void SetFrame_PictureJustConverted_IsNoEditAndStaysWhenConvertedAgain()
    {
        var session = new Session(new Random(1)) { Columns = 2 };
        session.OpenPicture(FlatPicture());
        var frame = new ExportFrame(20, 20, 4, 1, 1) { Style = PixelStyle.Gap, EdgeColor = 0x123456 };

        session.SetFrame(frame);

        Assert.True(session.IsDirty);
        Assert.False(session.HasUnsavedEdits);
        session.Reconvert();
        Assert.Equal(frame, session.Frame);
        session.Undo();
        Assert.Equal(frame, session.Frame);
        session.OpenPicture(FlatPicture());
        Assert.NotEqual(frame, session.Frame);
        session.Clear();
        Assert.Equal(1280, session.Frame.Width);
    }

    [Fact]
    public void SaveProject_Frame_ComesBack()
    {
        var path = Path.Combine(_folder, "frame.tmonk");
        var saved = new Session(new Random(1));
        var frame = new ExportFrame(300, 200, 5, -3, 7) { Style = PixelStyle.Rounded, EdgeColor = 0x123456 };
        saved.SetFrame(frame);
        saved.SaveProject(path);
        var session = new Session();

        session.OpenProject(path);

        Assert.Equal(frame, session.Frame);
    }

    [Fact]
    public void SetTitle_Project_IsSavedWithItAndGoneWithAnotherPicture()
    {
        var path = Path.Combine(_folder, "title.tmonk");
        var session = new Session(new Random(1)) { Columns = 2 };
        session.SetTitle("Monk & tiles");
        Assert.True(session.IsDirty);
        session.SaveProject(path);
        session.OpenPicture(FlatPicture());
        Assert.Null(session.Title);

        session.OpenProject(path);

        Assert.Equal("Monk & tiles", session.Title);
        Assert.Throws<ArgumentException>(() => session.SetTitle("two\nlines"));
        session.SetTitle(null);
        Assert.Null(session.Title);
    }

    [Fact]
    public void OpenProject_PaintedAfterFilling_StillKnowsTheShades()
    {
        var path = Path.Combine(_folder, "painted.tmonk");
        var session = new Session(new Random(1)) { Columns = 8 };
        session.OpenPicture(FlatPicture());
        session.SelectPalette(0);
        session.Brush = session.Brush with { Foreground = 5 };
        session.Paint(1, 1, checkpoint: true);
        session.SaveProject(path);
        var opened = new Session();

        opened.OpenProject(path);

        Assert.DoesNotContain(ColorMath.Shade(0x203080), opened.Colors.Colors);
        Assert.Equal(session.DocumentColorCount, opened.DocumentColorCount);
        Assert.Equal(session.Document.Palette.Colors, opened.Document.Palette.Colors);
        opened.SetShadeOffset(9);
        Assert.Contains(ColorMath.Shade(0x203080, 9), opened.Document.Palette.Colors);
    }

    [Fact]
    public void OpenProject_FileThatDoesNotNameTheShades_FindsThemByTheirUse()
    {
        var path = Path.Combine(_folder, "older.tmonk");
        var session = new Session(new Random(1)) { Columns = 2 };
        session.OpenPicture(FlatPicture());
        session.SaveProject(path);
        ProjectFile.Save(ProjectFile.Load(path) with { Shades = null }, path);
        var opened = new Session();

        opened.OpenProject(path);

        Assert.Equal(1, opened.Colors.Count);
        Assert.Equal(session.DocumentColorCount, opened.DocumentColorCount);
    }

    [Fact]
    public void SaveProject_ErasedInTheColorOfAShadeAndFilled_OpensAgain()
    {
        var path = Path.Combine(_folder, "shade.tmonk");
        var session = new Session(new Random(1));
        var shade = ColorMath.Shade(session.CanvasColor!.Value);
        session.FillBlanks();
        session.Erase(1, 1, session.EraseColor(), checkpoint: true);
        session.SetCanvasColor(shade);
        session.Erase(5, 5, session.EraseColor(), checkpoint: true);
        session.SetShadeOffset(9);
        Assert.Equal(shade, session.Document.Palette[session.Document[5, 5].Background]);
        session.FillBlanks();
        session.SaveProject(path);
        var opened = new Session();

        opened.OpenProject(path);

        Assert.Equal(session.Document.Cells.ToArray(), opened.Document.Cells.ToArray());
        Assert.Equal(session.DocumentColorCount, opened.DocumentColorCount);
    }

    [Fact]
    public void OpenProject_ShadeThatEmptyCellsShow_IsAnOrdinaryColor()
    {
        var path = Path.Combine(_folder, "flat.tmonk");
        var shade = ColorMath.Shade(0x203080);
        var document = new TileDocument(new Session().Tiles, new Palette([0x203080, shade]), 2, 1);
        document[0, 0] = new TileCell(2, 1, 0);
        document[1, 0] = new TileCell(0, 1, 1);
        ProjectFile.Save(new TileProject(document, Shades: new Dictionary<int, int> { [1] = 0 }), path);
        var session = new Session();
        session.OpenProject(path);

        session.SetShadeOffset(9);

        Assert.Equal(shade, session.Document.Palette[session.Document[1, 0].Background]);
    }

    [Fact]
    public void RecolorEmpty_ColorOfAShade_GivesTheCellsAColorOfTheirOwn()
    {
        var session = new Session(new Random(1));
        var shade = ColorMath.Shade(session.CanvasColor!.Value);
        session.FillBlanks();
        session.Erase(1, 1, session.EraseColor(), checkpoint: true);

        session.RecolorEmpty(shade, only: null);
        session.SetShadeOffset(9);

        Assert.Equal(shade, session.CanvasColor);
    }

    [Fact]
    public void Undo_AfterSavingUnderAnotherName_KeepsTheNewNameTitleAndFrame()
    {
        var (first, second) = (Path.Combine(_folder, "first.tmonk"), Path.Combine(_folder, "second.tmonk"));
        var session = new Session(new Random(1));
        session.SaveProject(first);
        session.Paint(1, 1, checkpoint: true);
        var frame = new ExportFrame(20, 20, 4, 1, 1);
        session.SetFrame(frame);
        session.SetTitle("Monk");
        session.SaveProject(second);

        session.Undo();

        Assert.Equal((second, "Monk", frame), (session.ProjectPath, session.Title, session.Frame));
        session.Redo();
        Assert.Equal(second, session.ProjectPath);
    }

    [Fact]
    public void Undo_AfterAnotherProject_GivesTheFileTitleFrameAndPreprocessingBack()
    {
        var other = Path.Combine(_folder, "other.tmonk");
        new Session().SaveProject(other);
        var mine = Path.Combine(_folder, "mine.tmonk");
        var session = new Session(new Random(1)) { Preprocessing = new Preprocessing { Dark = 30 } };
        var frame = new ExportFrame(20, 20, 4, 1, 1);
        session.SetFrame(frame);
        session.SetTitle("Mine");
        session.SaveProject(mine);
        session.OpenProject(other);
        Assert.Equal((other, null, 0), (session.ProjectPath, session.Title, session.Preprocessing.Dark));

        session.Undo();

        Assert.Equal((mine, "Mine", frame, 30), (session.ProjectPath, session.Title, session.Frame, session.Preprocessing.Dark));
        session.Redo();
        Assert.Equal((other, null, 0), (session.ProjectPath, session.Title, session.Preprocessing.Dark));
    }

    [Fact]
    public void Undo_AfterClear_GivesTheTitleBack()
    {
        var session = new Session(new Random(1));
        session.SetTitle("Monk");
        session.Clear();

        session.Undo();

        Assert.Equal("Monk", session.Title);
    }

    [Fact]
    public void Undo_AfterResampleGridOrColors_GivesTheSettingsBack()
    {
        var session = new Session(new Random(1)) { Columns = 8 };
        session.OpenPicture(FlatPicture());
        session.KeepPalette = true;

        session.Resample(4);
        session.Undo();
        Assert.Equal((8, 8), (session.Document.Columns, session.Columns));

        session.ConvertToGrid(5, 6);
        Assert.Equal((5, 6), (session.Document.Columns, session.Document.Rows));
        session.Undo();
        Assert.Equal((8, null), (session.Columns, session.Rows));

        session.ConvertToColors(4);
        Assert.Equal((4, false), (session.PaletteSize, session.KeepPalette));
        session.Undo();
        Assert.Equal((32, true), (session.PaletteSize, session.KeepPalette));
    }

    [Fact]
    public void Undo_AfterAnotherPicture_KnowsTheProportionsOfTheFirst()
    {
        var session = new Session(new Random(1)) { Columns = 8 };
        session.OpenPicture(FlatPicture());
        var rows = session.RowsForColumns(4);
        var wide = Path.Combine(_folder, "wide.png");
        ImageFile.SavePng(new RgbImage(40, 4, 0x203080), wide);
        session.OpenPicture(wide);

        session.Undo();

        Assert.Equal(rows, session.RowsForColumns(4));
    }

    [Fact]
    public void ConvertToGrid_TooManySamples_LeavesTheSettings()
    {
        var session = new Session(new Random(1)) { Columns = 8 };
        session.OpenPicture(FlatPicture());

        Assert.ThrowsAny<Exception>(() => session.ConvertToGrid(4096, 4096));

        Assert.Equal((8, null), (session.Columns, session.Rows));
        session.Reconvert();
    }

    [Fact]
    public void RowsForColumns_ProjectJustOpened_FollowsThePicture()
    {
        var picture = Path.Combine(_folder, "odd.png");
        ImageFile.SavePng(new RgbImage(100, 37, 0x203080), picture);
        var path = Path.Combine(_folder, "odd.tmonk");
        var session = new Session(new Random(1)) { Columns = 4 };
        session.OpenPicture(picture);
        session.SaveProject(path);
        var opened = new Session();

        opened.OpenProject(path);

        Assert.Equal(session.RowsForColumns(400), opened.RowsForColumns(400));
        File.Delete(picture);
        opened.OpenProject(path);
        Assert.InRange(opened.RowsForColumns(4), 1, 4);
    }

    [Fact]
    public void Resample_PictureGone_KeepsTheShapeOfTheDrawing()
    {
        var picture = FlatPicture();
        var session = new Session(new Random(1)) { Columns = 20 };
        session.OpenPicture(picture);
        File.Delete(picture);
        session.ResizeDocument(10, 6);
        session.UseTileset(new Tileset([new Tile("wide", TileMask.Parse("#...", "...."))]));

        session.Resample(20);

        Assert.Equal((20, 12), (session.Document.Columns, session.Document.Rows));
    }

    [Fact]
    public void Undo_TileCountOrOffsetChangedLater_KeepsThem()
    {
        var session = new Session(new Random(1));
        session.Paint(1, 1, checkpoint: true);
        session.SetTileCount(8);
        session.SetShadeOffset(5);

        session.Undo();

        Assert.Equal((8, 5), (session.TileCount, session.ShadeOffset));
    }

    [Fact]
    public void Undo_PaletteSizeSetWithoutAPicture_KeepsIt()
    {
        var session = new Session(new Random(1));
        session.Paint(1, 1, checkpoint: true);
        session.ConvertToColors(8);

        session.Undo();
        Assert.Equal(8, session.PaletteSize);
        session.Redo();

        Assert.Equal(8, session.PaletteSize);
    }

    [Fact]
    public void HasUnsavedEdits_TileCountOrUndoAfterConverting_IsFalse()
    {
        var session = new Session(new Random(1)) { Columns = 8 };
        session.OpenPicture(FlatPicture());

        session.SetTileCount(8);
        Assert.False(session.HasUnsavedEdits);
        session.Paint(1, 1, checkpoint: true);
        Assert.True(session.HasUnsavedEdits);
        session.Undo();

        Assert.False(session.HasUnsavedEdits);
        session.Redo();
        Assert.True(session.HasUnsavedEdits);
    }

    [Fact]
    public void RowsForColumns_TilesetShownOfAnotherSize_IsWhatTheConversionGives()
    {
        var session = new Session(new Random(1)) { Columns = 8 };
        session.OpenPicture(FlatPicture());
        var tall = new Tileset([new Tile("a", TileMask.Parse("#", ".", ".", ".")), new Tile("b", TileMask.Parse("#", "#", ".", "."))]);
        session.StartWith(session.Library.Add(tall));
        session.OpenPicture(FlatPicture());
        session.SelectTileset(0);

        var rows = session.RowsForColumns(8);
        session.Reconvert();

        Assert.Equal(session.Document.Rows, rows);
    }

    [Fact]
    public void Redo_AfterPaint_PaintsAgain()
    {
        var session = new Session(new Random(1));
        session.Paint(1, 1, checkpoint: true);
        var painted = session.Document.Cells.ToArray();
        Assert.False(session.Redo());
        session.Undo();

        Assert.True(session.Redo());

        Assert.Equal(painted, session.Document.Cells.ToArray());
        session.Undo();
        session.Paint(2, 2, checkpoint: true);
        Assert.False(session.Redo());
    }

    [Fact]
    public void FillPixels_HugeDrawing_IsRefused()
    {
        var session = new Session();
        session.ResizeDocument(4096, 1400);

        Assert.Throws<InvalidOperationException>(() => session.FillPixels(0, 0));
    }

    [Fact]
    public void LoadTiles_FileOrFolder_AddsATileset()
    {
        var file = Path.Combine(_folder, "my.tiles");
        ProjectFile.SaveTileset(new Tileset([new Tile("a", TileMask.Parse("#."))]), file);
        var pictures = Directory.CreateDirectory(Path.Combine(_folder, "pictures")).FullName;
        ImageFile.SavePng(new RgbImage(2, 3), Path.Combine(pictures, "one.png"));
        ImageFile.SavePng(new RgbImage(2, 3, 0xFFFFFF), Path.Combine(pictures, "two.PNG"));
        var session = new Session();

        session.LoadTiles(file, "*.png");
        Assert.Equal((1, 2, 1), (session.Tiles.Count, session.Tiles.Width, session.Tiles.Height));
        session.LoadTiles(pictures, "*.png");

        Assert.Equal((2, 2, 3), (session.Tiles.Count, session.Tiles.Width, session.Tiles.Height));
        Assert.Equal(3, session.Library.Count);
    }
}
