namespace TilesetMonk.App;

/// <summary>
/// The open work: the document, where it came from, the conversion settings, the brush and the undo history.
/// Everything here is independent of the screen, so it can be tested without a window. It starts with the built-in tiles and
/// palette. Parts of it are in files of the same name: <c>Session.Tilesets.cs</c>, <c>Session.Palettes.cs</c>,
/// <c>Session.Conversion.cs</c>, <c>Session.Blanks.cs</c>, <c>Session.Pixels.cs</c>, <c>Session.Output.cs</c> and
/// <c>Session.Undo.cs</c>.
/// </summary>
public sealed partial class Session
{
    /// <summary>The most colors a document can have in the app; the canvas palette's top entries are the interface's.</summary>
    public const int MaxColors = 240;

    // The values at start, which Clear gives back.
    private const int StartColumns = 80;
    private const int StartRows = 30;
    private const int DefaultConversionColumns = 120;
    private const int DefaultPaletteSize = 32;
    private static readonly Brush _startBrush = new(1, 1, 0, BrushMode.All);

    // The palette id in the origin of a shade whose color belongs to no palette: the index is then of the document's palette.
    private static readonly Guid _documentColors = Guid.Empty;

    // The owner of the document's blank tile that the eraser paints: no tileset has this id.
    private static readonly Guid _eraserOrigin = Guid.Empty;

    private readonly List<Snapshot> _undo = [];
    private readonly List<Snapshot> _redo = [];
    private readonly Random _random;

    // True from a conversion until the next change that converting again would lose; see HasUnsavedEdits.
    private bool _freshConversion;

    // True when something was changed that converting keeps, but Clear does not: the first for what undo gives back (pixels, outline,
    // shades), the second for what it does not (title, frame, settings).
    private bool _keptChanges;
    private bool _changedSettings;

    // Which drawing is open: a new one for each picture or project opened and each Clear, the same when it is converted again or
    // saved under another name. Undo gives the file settings back only when it goes to another drawing (InThisDrawing).
    private Guid _drawingId = Guid.NewGuid();

    // The tileset (library id) that painted each document tile, by tile index; null, or past the end, for a tile no tileset has
    // claimed yet (from a project file, or the starting tiles). Replaced, never changed in place, so undo steps can share it.
    private Guid?[] _origins = [];

    // The palette color (palette id and index) that each document color was painted with, by palette index; null, or past the end,
    // for a color of no palette (one added for empty cells, or changed by itself). Replaced, never changed in place.
    private ColorOrigin?[] _colorOrigins = [];

    /// <summary>Starts with the built-in tiles and palette.</summary>
    /// <param name="random">Picks the tiles of <see cref="RandomTiles"/>; tests pass one with a fixed seed. Null for a shared one.</param>
    public Session(Random? random = null)
    {
        _random = random ?? Random.Shared;
        Palettes = new PaletteLibrary([BuiltInTiles.DefaultPalette()]);
        Document = new TileDocument(BuiltInTiles.Create(), Palettes.Current, StartColumns, StartRows);
        OwnAllColors();
    }

    /// <summary>Tells one drawing from another: new for each picture or project opened and each Clear, and given back by undo.</summary>
    public Guid DrawingId => _drawingId;

    public TileDocument Document { get; private set; }

    /// <summary>
    /// The palettes to paint with, and the one selected (<see cref="Colors"/>), as <see cref="Library"/> holds the tilesets. The
    /// document keeps the colors it uses in a separate palette (<see cref="TileDocument.Palette"/>): painting with a color it does
    /// not have yet adds it, and each document color belongs to the palette color that painted it, so editing a palette changes
    /// the cells painted from it and never cells painted from another palette. The picture palette
    /// (<see cref="PaletteLibrary.Picture"/>) holds the colors of the picture converted or the project opened.
    /// </summary>
    public PaletteLibrary Palettes { get; private set; }

    /// <summary>The selected palette: the colors in the panel, which the brush's two colors are indexes of.</summary>
    public Palette Colors => Palettes.Current;

    /// <summary>
    /// The tilesets to paint with, and the one selected (<see cref="Tiles"/>). The document keeps the tiles it uses in a separate
    /// tileset (<see cref="TileDocument.Tileset"/>): painting with a tile it does not have yet adds the tile to it, so cells
    /// painted from different tilesets keep their shapes. Each document tile belongs to the tileset that painted it: a tile with the
    /// same name and pixels painted from another tileset (a copy, say) becomes another document tile, so editing a tile in one
    /// tileset never changes cells painted from another.
    /// </summary>
    public TilesetLibrary Library { get; private set; } = new([BuiltInTiles.Create()]);

    /// <summary>The selected tileset: the tiles in the panel, which painting, the tile editor and converting use.</summary>
    public Tileset Tiles => Library.Current;

    public Brush Brush
    {
        get;
        set
        {
            if (value.Foreground != field.Foreground)
            {
                OtherPixelColor = null;
            }

            field = value;
        }
    } = _startBrush;

    public string? ProjectPath { get; private set; }

    public string? SourceImage { get; private set; }

    public int Columns { get; set; } = DefaultConversionColumns;

    /// <summary>The conversion rows, or null to follow the picture's proportions.</summary>
    public int? Rows { get; set; }

    public int PaletteSize { get; set; } = DefaultPaletteSize;

    /// <summary>
    /// How many tiles of the tileset shown converting and Random use, from the first: null for all. Saved with the project; changing
    /// it does not convert.
    /// </summary>
    public int? TileCount
    {
        get;
        set => field = value is null or (>= 1 and <= Tileset.MaxTiles)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, $"The tile count is 1 to {Tileset.MaxTiles}, or all.");
    }

    /// <summary>
    /// Sets <see cref="TileCount"/> for the user: it is saved with the project, so a new count marks the project as changed. Not an
    /// undo step, as the preprocessing.
    /// </summary>
    public void SetTileCount(int? count)
    {
        if (count == TileCount)
        {
            return;
        }

        TileCount = count;
        MarkChangedKeptByConverting();
    }

    /// <summary>The number of tiles of the tileset shown that converting and Random use (<see cref="TileCount"/>, at most all).</summary>
    public int UsedTiles => Math.Min(TileCount ?? Tiles.Count, Tiles.Count);

    /// <summary>
    /// Tone and sharpening changes made to the picture's samples before the tiles are fitted; used by every conversion and saved
    /// with the project. Changing it does not convert; <see cref="Reconvert"/> does. Not part of undo, but undoing the opening of
    /// another file gives it back.
    /// </summary>
    public Preprocessing Preprocessing
    {
        get;
        set
        {
            if (!value.IsValid)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, Preprocessing.Limits);
            }

            if (value == field)
            {
                return;
            }

            // Saved with the project, so a change marks it as changed.
            field = value;
            MarkChangedKeptByConverting();
        }
    }

    /// <summary>
    /// True when the picture palette was chosen by hand (taken from another picture, or colors changed): converting the picture again
    /// then uses the picture palette instead of picking one. <c>colors &lt;n&gt;</c> and another picture set it back to false.
    /// </summary>
    public bool KeepPalette { get; set; }

    /// <summary>
    /// True when the kept palette was sampled from another picture or project (<see cref="UsePaletteFrom"/>), also when colors were
    /// changed afterwards; false when it is a fitted palette changed by hand. The panel shows "sampled" or "edited".
    /// </summary>
    public bool SampledPalette { get; set; }

    /// <summary>True when the document has changed since it was opened or saved (the * by the name).</summary>
    public bool IsDirty
    {
        get;
        private set
        {
            field = value;
            if (value)
            {
                _freshConversion = false;
            }
            else
            {
                _keptChanges = false;
                _changedSettings = false;
            }
        }
    }

    /// <summary>
    /// True when the document has unsaved changes that converting again would lose. A picture just converted (opened, or
    /// converted again) has none until something is changed after it: converting it again gives the same cells back.
    /// </summary>
    public bool HasUnsavedEdits => IsDirty && !_freshConversion;

    /// <summary>
    /// True when Clear would lose unsaved changes: those of <see cref="HasUnsavedEdits"/>, and what converting keeps, such as pixels,
    /// the outline, the title and the settings of the Pre tab.
    /// </summary>
    public bool HasUnsavedChanges => HasUnsavedEdits || (IsDirty && (_keptChanges || _changedSettings));

    /// <summary>
    /// True to paint each cell with a random tile from the tiles that have set pixels (empty tiles are skipped), to fill an area.
    /// The brush colors and mode apply as usual; with <see cref="BrushMode.Colors"/> no tile is painted, so it has no effect.
    /// </summary>
    public bool RandomTiles { get; set; }

    /// <summary>Raised when the tileset or palette object changes, so the screen can update glyphs and colors.</summary>
    public event Action? AppearanceChanged;

    // Marks the project as changed by something that converting the picture again keeps: a picture just converted, or a project
    // without unsaved changes, then still has nothing to lose by it (HasUnsavedEdits).
    private void MarkChangedKeptByConverting(bool checkpoint = false, bool isUndoStep = false)
    {
        var fresh = _freshConversion || !IsDirty;
        if (checkpoint)
        {
            Checkpoint();
        }

        IsDirty = true;
        _freshConversion = fresh;
        _keptChanges |= isUndoStep;
        _changedSettings |= !isUndoStep;
    }

    /// <summary>
    /// Paints one cell with the brush. Returns false if the cell is outside the document or already looks like that.
    /// With <paramref name="checkpoint"/>, the document is remembered for undo first, but only if the cell really changes.
    /// </summary>
    public bool Paint(int column, int row, bool checkpoint)
    {
        // An erasing brush paints nothing: the app erases with it (Erase).
        if (Brush.Mode == BrushMode.Erase || column < 0 || row < 0 || column >= Document.Columns || row >= Document.Rows)
        {
            return false;
        }

        var cell = Document[column, row];
        var brush = BrushForCell();
        List<int> addedColors = [];
        if (brush.Mode != BrushMode.Tile)
        {
            // The brush's colors are colors of the selected palette; the cell gets the document's copies of them, made if needed.
            brush = brush with
            {
                Foreground = DocumentColorFor(brush.Foreground, addedColors),
                Background = DocumentColorFor(brush.Background, addedColors),
            };
        }

        Tile? added = null;
        if (brush.Mode != BrushMode.Colors)
        {
            // The brush's tile is a tile of the selected tileset; the cell gets the document's copy of it, made if needed.
            var tile = Tiles[brush.Tile];
            var index = DocumentTileOf(tile, Library.CurrentId);
            if (index < 0)
            {
                CheckCanAdd(tile);
                added = tile;
                index = Document.Tileset.Count;
            }

            brush = brush with { Tile = index };
        }

        var painted = brush.Apply(cell);
        if (painted == cell)
        {
            return false;
        }

        if (checkpoint)
        {
            Checkpoint();
        }

        if (added is not null)
        {
            Document.Tileset = Document.Tileset.Add(added);
            AppearanceChanged?.Invoke();
        }

        if (addedColors.Count > 0)
        {
            var first = Document.Palette.Count;
            Document.Palette = new Palette([.. Document.Palette.Colors, .. addedColors.Select(i => Colors[i])]);
            for (var i = 0; i < addedColors.Count; i++)
            {
                SetColorOrigin(first + i, new ColorOrigin(Palettes.CurrentId, addedColors[i]));
            }

            AppearanceChanged?.Invoke();
        }

        if (brush.Mode != BrushMode.Colors)
        {
            Claim(brush.Tile, Library.CurrentId);
        }

        Document[column, row] = painted;
        IsDirty = true;
        return true;
    }

    /// <summary>
    /// The document color an eraser stroke paints with: the canvas color (<see cref="CanvasColor"/>), or the brush's background when
    /// no cell is empty (when it has been painted; otherwise color 0). Taken once at the start of a stroke, because finding the canvas color reads every cell.
    /// </summary>
    public byte EraseColor()
    {
        if (CanvasColor is not { } color)
        {
            return (byte)(DocumentColorOf(Brush.Background) ?? 0);
        }

        return PlainColorOf(color) is >= 0 and var plain ? (byte)plain : Document.Palette.Nearest(color);
    }

    /// <summary>
    /// Makes one cell blank: a tile with no set pixels, in <paramref name="color"/> on both sides. Returns false if the cell is
    /// outside the document or already blank in that color. The blank tile belongs to no tileset, so editing a tile never changes
    /// erased cells; it is added to the document when missing. With <paramref name="checkpoint"/>, the document is remembered for
    /// undo first, but only if the cell really changes.
    /// </summary>
    public bool Erase(int column, int row, byte color, bool checkpoint)
    {
        if (column < 0 || row < 0 || column >= Document.Columns || row >= Document.Rows)
        {
            return false;
        }

        var tiles = Document.Tileset;
        var blank = Enumerable.Range(0, tiles.Count).FirstOrDefault(i => OriginOf(i) == _eraserOrigin && tiles[i].Mask.SetCount == 0, -1);
        if (blank < 0)
        {
            // A project file keeps no owners: its blank tile from an earlier session is unclaimed, and is used again.
            blank = Enumerable.Range(0, tiles.Count).FirstOrDefault(i => OriginOf(i) is null && tiles[i] is { Name: "blank", Mask.SetCount: 0 }, -1);
            if (blank >= 0)
            {
                Claim(blank, _eraserOrigin);
            }
        }

        var cell = Document[column, row];
        if (blank >= 0 && cell == new TileCell(blank, color, color))
        {
            return false;
        }

        if (blank < 0 && tiles.Count >= Tileset.MaxTiles)
        {
            throw new InvalidOperationException($"The drawing uses {Tileset.MaxTiles} different tiles, the most it can hold; there is no room for a blank one.");
        }

        if (checkpoint)
        {
            Checkpoint();
        }

        if (blank < 0)
        {
            blank = tiles.Count;
            Document.Tileset = tiles.Add(new Tile("blank", TileMask.Empty(tiles.Width, tiles.Height)));
            Claim(blank, _eraserOrigin);
            AppearanceChanged?.Invoke();
        }

        Document[column, row] = new TileCell(blank, color, color);
        IsDirty = true;
        return true;
    }

    // The brush, with a random tile that is not empty when RandomTiles is on (and the tileset has such tiles).
    private Brush BrushForCell()
    {
        if (!RandomTiles || Brush.Mode == BrushMode.Colors)
        {
            return Brush;
        }

        var tileset = Tiles;
        var shapes = Enumerable.Range(0, UsedTiles).Where(i => tileset[i].Mask.SetCount > 0).ToArray();
        return shapes.Length == 0 ? Brush : Brush with { Tile = shapes[_random.Next(shapes.Length)] };
    }

    /// <summary>
    /// Takes tile and colors from a cell into the brush. The tile is looked for in the selected tileset, then in the others (which
    /// is then selected); a tile in no tileset leaves the brush's tile as it was.
    /// </summary>
    public void Pick(int column, int row)
    {
        if (column < 0 || row < 0 || column >= Document.Columns || row >= Document.Rows)
        {
            return;
        }

        var cell = Document[column, row];
        PickColors(cell);
        var tile = Document.Tileset[cell.Tile];
        var origin = OriginOf(cell.Tile);

        // The tileset that painted the tile first, then the selected one, then the others.
        foreach (var set in Enumerable.Range(0, Library.Count).OrderBy(i => Library.Ids[i] == origin ? 0 : i == Library.Selected ? 1 : 2))
        {
            var index = IndexIn(Library.Sets[set], tile);
            if (index >= 0)
            {
                if (set != Library.Selected)
                {
                    Library = Library.Select(set);
                    AppearanceChanged?.Invoke();
                }

                Brush = Brush with { Tile = index };
                return;
            }
        }
    }

    // The colors of a cell go to the brush as colors of the palette that painted the foreground (selected when it is another), or
    // of the selected palette when the same color is in it; a color in neither leaves the brush's color as it was.
    private void PickColors(TileCell cell)
    {
        if (ColorOriginOf(cell.Foreground) is { } origin && origin.Palette != Palettes.CurrentId)
        {
            var palette = IndexOf(Palettes.Ids, origin.Palette);
            if (palette >= 0)
            {
                Palettes = Palettes.Select(palette);
                AppearanceChanged?.Invoke();
            }
        }

        Brush = Brush with
        {
            Foreground = (byte)(PaletteIndexOf(cell.Foreground) ?? Brush.Foreground),
            Background = (byte)(PaletteIndexOf(cell.Background) ?? Brush.Background),
        };
        ClampBrush();
    }

    /// <summary>Opens a picture and converts it with the current settings and tileset.</summary>
    public void OpenPicture(string path)
    {
        var full = Path.GetFullPath(path);
        var image = LoadPicture(full);
        // A new picture gets a palette picked from it: a palette kept for the picture before (colors from, colors changed) is
        // for converting that picture again. The undo step is taken first, so undo gives the kept palette back.
        Replace(Convert(image, fitPalette: true));
        _drawingId = Guid.NewGuid();
        KeepPalette = false;
        SampledPalette = false;
        SourceImage = full;
        ProjectPath = null;
        _frame = null;
        Title = null;
        _keptChanges = false;
        _changedSettings = false;
        FinishConversion();
    }

    public void OpenProject(string path)
    {
        var full = Path.GetFullPath(path);
        var project = ProjectFile.Load(full);
        if (project.Document.Palette.Count > MaxColors)
        {
            throw new InvalidDataException($"The project has {project.Document.Palette.Count} colors; the app shows at most {MaxColors}.");
        }

        Replace(project.Document);
        _drawingId = Guid.NewGuid();
        _origins = [];
        ShadeOffset = project.ShadeOffset;
        _frame = project.Frame;
        Title = project.Title;
        TakePicturePalette(ShadesOf(project));
        ProjectPath = full;
        SourceImage = project.SourceImage;
        _sourceSize = null;
        _sizeAskedFor = null;
        if (project.Conversion is { } conversion)
        {
            Columns = conversion.Columns;
            Rows = conversion.Rows;
            PaletteSize = Math.Min(conversion.PaletteSize, MaxColors);
            KeepPalette = conversion.KeepPalette;
            SampledPalette = conversion.SampledPalette;
            Preprocessing = conversion.Preprocessing;
            TileCount = conversion.TileCount;
        }
        else
        {
            // A drawing saved without a picture: the settings of an earlier document do not belong to it.
            (Columns, Rows, PaletteSize, KeepPalette, SampledPalette) = (Document.Columns, null, DefaultPaletteSize, false, false);
            Preprocessing = default;
            TileCount = null;
        }

        IsDirty = false;
    }

    public void SaveProject(string? path)
    {
        var target = path is null ? ProjectPath : Path.GetFullPath(path);
        if (target is null)
        {
            throw new InvalidOperationException("The project has no file name yet; use 'save <file.tmonk>'.");
        }

        var conversion = new ConversionOptions
        {
            Columns = Columns,
            Rows = Rows,
            PaletteSize = PaletteSize,
            KeepPalette = KeepPalette,
            SampledPalette = SampledPalette,
            Preprocessing = Preprocessing,
            TileCount = TileCount,
        };
        ProjectFile.Save(new TileProject(Document, SourceImage, conversion, ShadeOffset, _frame, Title, Shades()), target);
        ProjectPath = target;
        IsDirty = false;
    }

    /// <summary>Changes the outline of the tiles (one undo step).</summary>
    public void SetOutline(TileOutline outline, bool checkpoint = true)
    {
        ArgumentNullException.ThrowIfNull(outline);
        if (outline == Document.Outline)
        {
            return;
        }

        MarkChangedKeptByConverting(checkpoint, isUndoStep: true);
        Document.Outline = outline;
        AppearanceChanged?.Invoke();
    }

    /// <summary>
    /// Starts again as at start, in one undo step: an empty drawing in the tileset and palette shown, no project or picture, the
    /// picture palette gone (the saved tilesets and palettes stay), and the grid, palette size, tile count, preprocessing, Random
    /// and brush back to their start values. Nothing is unsaved afterwards.
    /// </summary>
    public void Clear()
    {
        Checkpoint();
        _drawingId = Guid.NewGuid();
        Palettes = Palettes.WithoutPicture();
        Document = new TileDocument(Tiles, Colors, StartColumns, StartRows);
        _origins = [];
        OwnAllColors();
        ProjectPath = null;
        SourceImage = null;
        Columns = DefaultConversionColumns;
        Rows = null;
        PaletteSize = DefaultPaletteSize;
        TileCount = null;
        KeepPalette = false;
        SampledPalette = false;
        _sourceSize = null;
        Preprocessing = default;
        RandomTiles = false;
        AutoFillBlanks = true;
        _frame = null;
        Title = null;
        ShadeOffset = ColorMath.DefaultShadeOffset;
        Brush = _startBrush;
        OtherPixelColor = null;
        ClampBrush();
        IsDirty = false;
        _freshConversion = false;
        AppearanceChanged?.Invoke();
    }

    private void ClampBrush()
    {
        var maxColor = (byte)(Colors.Count - 1);
        Brush = Brush with
        {
            Tile = Math.Min(Brush.Tile, Tiles.Count - 1),
            Foreground = Math.Min(Brush.Foreground, maxColor),
            Background = Math.Min(Brush.Background, maxColor),
        };
    }

    private void Replace(TileDocument document, FileState? files = null)
    {
        Checkpoint(files: files);
        Document = document;
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>The place of a tileset or palette among the ids of its library, or -1.</summary>
    internal static int IndexOf(IReadOnlyList<Guid> ids, Guid id)
    {
        for (var i = 0; i < ids.Count; i++)
        {
            if (ids[i] == id)
            {
                return i;
            }
        }

        return -1;
    }
}
