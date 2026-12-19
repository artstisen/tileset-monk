using System.Collections.Immutable;

namespace TilesetMonk.App;

/// <summary>
/// The open work: the document, where it came from, the conversion settings, the brush and the undo history.
/// Everything here is independent of the screen, so it can be tested without a window. It starts with the built-in tiles and
/// palette.
/// </summary>
public sealed partial class Session
{
    /// <summary>The most colors a document can have in the app; the canvas palette's top entries are the interface's.</summary>
    public const int MaxColors = 240;

    private const int MaxUndo = 100;

    private readonly List<Snapshot> _undo = [];
    private readonly List<Snapshot> _redo = [];
    private readonly Random _random;

    // The size of the source picture, from the last conversion; unknown for a project until it is converted again.
    private (int Width, int Height)? _sourceSize;

    private const int DefaultPaletteSize = 32;

    // The source picture as last read, so the preview of the preprocessing does not read the file again for every change.
    private (string Path, RgbImage Picture)? _picture;
    private (RgbImage Picture, int Columns, int? Rows, int TileWidth, int TileHeight)? _sourceKey;
    private RgbImage? _sourceSamples;
    private (RgbImage Source, Preprocessing Settings)? _previewKey;
    private RgbImage? _previewSamples;

    // True from a conversion until the next change; see HasUnsavedEdits.
    private bool _freshConversion;

    // Which drawing is open: a new one for each picture or project opened and each Clear, the same when it is converted again or
    // saved under another name. Undo gives the file settings back only when it goes to another drawing (Restore).
    private Guid _drawingId = Guid.NewGuid();

    // The tileset (library id) that painted each document tile, by tile index; null, or past the end, for a tile no tileset has
    // claimed yet (from a project file, or the starting tiles). Replaced, never changed in place, so undo steps can share it.
    private Guid?[] _origins = [];

    // The palette color (palette id and index) that each document color was painted with, by palette index; null, or past the end,
    // for a color of no palette (one added for empty cells, or changed by itself). Replaced, never changed in place.
    private ColorOrigin?[] _colorOrigins = [];

    // The palette id in the origin of a shade whose color belongs to no palette: the index is then of the document's palette.
    private static readonly Guid _documentColors = Guid.Empty;

    // The owner of the document's blank tile that the eraser paints: no tileset has this id.
    private static readonly Guid _eraserOrigin = Guid.Empty;

    /// <summary>Starts with the built-in tiles and palette.</summary>
    /// <param name="random">Picks the tiles of <see cref="RandomTiles"/>; tests pass one with a fixed seed. Null for a shared one.</param>
    public Session(Random? random = null)
    {
        _random = random ?? Random.Shared;
        Palettes = new PaletteLibrary([BuiltInTiles.DefaultPalette()]);
        Document = new TileDocument(BuiltInTiles.Create(), Palettes.Current, 80, 30);
        OwnAllColors();
    }

    public TileDocument Document { get; private set; }

    /// <summary>
    /// The palettes to paint with, and the one selected (<see cref="Colors"/>), as <see cref="Library"/> holds the tilesets. The
    /// document keeps the colors it uses in its own palette (<see cref="TileDocument.Palette"/>): painting with a color it does
    /// not have yet adds it, and each document color belongs to the palette color that painted it, so editing a palette changes
    /// the cells painted from it and never cells painted from another palette. The picture palette
    /// (<see cref="PaletteLibrary.Picture"/>) holds the colors of the picture converted or the project opened.
    /// </summary>
    public PaletteLibrary Palettes { get; private set; }

    /// <summary>The selected palette: the colors in the panel, which the brush's two colors are indexes of.</summary>
    public Palette Colors => Palettes.Current;

    /// <summary>
    /// The tilesets to paint with, and the one selected (<see cref="Tiles"/>). The document keeps the tiles it uses in a tileset
    /// of its own (<see cref="TileDocument.Tileset"/>): painting with a tile it does not have yet adds the tile to it, so cells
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
    } = new(1, 1, 0, BrushMode.All);

    public string? ProjectPath { get; private set; }

    public string? SourceImage { get; private set; }

    public int Columns { get; set; } = 120;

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
        set => field = value.IsValid
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, Preprocessing.Limits);
    }

    /// <summary>
    /// True when the picture palette was chosen by hand (taken from another picture, or colors changed): converting, also a new
    /// picture, then uses the picture palette instead of picking one. <c>colors &lt;n&gt;</c> sets it back to false.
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
        }
    }

    /// <summary>
    /// True when the document has unsaved changes that converting again would lose. A picture just converted (opened, or
    /// converted again) has none until something is changed after it: converting it again gives the same cells back.
    /// </summary>
    public bool HasUnsavedEdits => IsDirty && !_freshConversion;

    /// <summary>
    /// True to paint each cell with a random tile from the tiles that have set pixels (empty tiles are skipped), to fill an area.
    /// The brush colors and mode apply as usual; with <see cref="BrushMode.Colors"/> no tile is painted, so it has no effect.
    /// </summary>
    public bool RandomTiles { get; set; }

    /// <summary>
    /// True (at start) to fill the empty cells (<see cref="FillBlanks"/>) each time a picture is converted, as part of the same undo
    /// step. Not saved. Changing it does not change the drawing.
    /// </summary>
    public bool AutoFillBlanks { get; set; } = true;

    /// <summary>
    /// How far the shades of <see cref="FillBlanks"/> are from the color of their cells (<see cref="ColorMath.Shade"/>). Saved with
    /// the project and part of undo.
    /// </summary>
    public double ShadeOffset { get; private set; } = ColorMath.DefaultShadeOffset;

    /// <summary>
    /// Sets <see cref="ShadeOffset"/>, to one decimal, and gives the shades in the drawing their new colors; the tiles stay. An undo step when the
    /// drawing has shades and <paramref name="checkpoint"/> is true (false for the next clicks of a row).
    /// </summary>
    public void SetShadeOffset(double offset, bool checkpoint = true)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(offset, ColorMath.MinShadeOffset);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offset, ColorMath.MaxShadeOffset);
        offset = Math.Round(offset, 1);
        if (offset.Equals(ShadeOffset))
        {
            return;
        }

        // Converting the picture again gives the same shades.
        var hasShades = HasShades(_colorOrigins);
        MarkChangedKeptByConverting(checkpoint: hasShades && checkpoint);
        ShadeOffset = offset;
        if (!hasShades)
        {
            return;
        }

        var colors = Document.Palette.Colors.ToArray();
        for (var i = 0; i < colors.Length; i++)
        {
            if (ColorOriginOf(i) is { IsShade: true } shade && SourceOf(shade) is >= 0 and var source)
            {
                colors[i] = ColorMath.Shade(colors[source], offset);
            }
        }

        Document.Palette = new Palette(colors);
        AppearanceChanged?.Invoke();
    }

    /// <summary>Raised when the tileset or palette object changes, so the screen can update glyphs and colors.</summary>
    public event Action? AppearanceChanged;

    /// <summary>
    /// Remembers the document, the tilesets, the palettes, the owners of the document's tiles and colors, and the file and
    /// conversion settings (<see cref="FileState"/>) before a change, for <see cref="Undo"/>. Call it once per user action (a whole
    /// paint stroke). <paramref name="markDirty"/> false for a change of the tilesets only, which leaves the document as saved.
    /// <paramref name="files"/> are the settings before the change, when they are changed already.
    /// </summary>
    private void Checkpoint(bool markDirty = true, FileState? files = null)
    {
        _undo.Add(new Snapshot(Document.Clone(), Library, _origins, Palettes, _colorOrigins, files ?? Files(), markDirty, _freshConversion));
        if (_undo.Count > MaxUndo)
        {
            _undo.RemoveAt(0);
        }

        _redo.Clear();
        if (markDirty)
        {
            IsDirty = true;
        }
    }

    // Marks the project as changed by something that converting the picture again keeps: a picture just converted then still has
    // nothing to lose (HasUnsavedEdits).
    private void MarkChangedKeptByConverting(bool checkpoint = false)
    {
        var fresh = _freshConversion;
        if (checkpoint)
        {
            Checkpoint();
        }

        IsDirty = true;
        _freshConversion = fresh;
    }

    public bool Undo() => Swap(_undo, _redo);

    public bool Redo() => Swap(_redo, _undo);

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

    /// <summary>The document color that color <paramref name="index"/> of the selected palette painted, or null when none has yet.</summary>
    public int? DocumentColorOf(int index)
    {
        var origin = new ColorOrigin(Palettes.CurrentId, index);
        for (var i = 0; i < Document.Palette.Count; i++)
        {
            if (ColorOriginOf(i) == origin)
            {
                return i;
            }
        }

        return null;
    }

    /// <summary>
    /// The document's palette as it would be with color <paramref name="index"/> of the selected palette changed: every document
    /// color painted from it, and the shades of it (<see cref="FillBlanks"/>), follow.
    /// </summary>
    public Palette DocumentPaletteWith(int index, uint color)
    {
        var palette = Colors.With(index, color);
        var result = Document.Palette;
        for (var i = 0; i < result.Count; i++)
        {
            if (ColorOriginOf(i) is { } origin && origin.Palette == Palettes.CurrentId && origin.Index == index)
            {
                result = result.With(i, origin.ColorIn(palette, ShadeOffset));
            }
        }

        return result;
    }

    // The document color for a palette color: the one there is, or the place it gets when added (after those in addedColors).
    private byte DocumentColorFor(int index, List<int> addedColors)
    {
        if (DocumentColorOf(index) is { } existing)
        {
            return (byte)existing;
        }

        var position = addedColors.IndexOf(index);
        if (position < 0)
        {
            if (Document.Palette.Count + addedColors.Count >= MaxColors)
            {
                throw new InvalidOperationException($"The drawing uses {MaxColors} colors, the most it can hold.");
            }

            addedColors.Add(index);
            position = addedColors.Count - 1;
        }

        return (byte)(Document.Palette.Count + position);
    }

    // The palette index (of the selected palette) a document color stands for: the color it was painted from, or the same color.
    private int? PaletteIndexOf(int documentColor)
    {
        if (ColorOriginOf(documentColor) is { IsShade: false } origin && origin.Palette == Palettes.CurrentId && origin.Index < Colors.Count)
        {
            return origin.Index;
        }

        var color = Document.Palette[documentColor];
        for (var i = 0; i < Colors.Count; i++)
        {
            if (Colors[i] == color)
            {
                return i;
            }
        }

        return null;
    }

    private ColorOrigin? ColorOriginOf(int documentColor) => documentColor < _colorOrigins.Length ? _colorOrigins[documentColor] : null;

    private void SetColorOrigin(int documentColor, ColorOrigin? origin)
    {
        var origins = new ColorOrigin?[Math.Max(_colorOrigins.Length, documentColor + 1)];
        _colorOrigins.CopyTo(origins, 0);
        origins[documentColor] = origin;
        _colorOrigins = origins;
    }

    // Every document color is the color at the same place of the selected palette (a document just made from it).
    private void OwnAllColors() =>
        _colorOrigins = [.. Enumerable.Range(0, Document.Palette.Count).Select(i => (ColorOrigin?)new ColorOrigin(Palettes.CurrentId, i))];

    // A document just converted or opened: its palette becomes the picture palette, selected, and owns every color. Any shades a
    // project was saved with (FillBlanks, ShadesOf) are left out of the picture palette and belong to the colors they are made from.
    private void TakePicturePalette(IReadOnlyDictionary<int, int> shades)
    {
        Palettes = Palettes.WithPicture(shades.Count == 0 ? Document.Palette : PaletteWithoutShades(Document.Palette, shades));
        var id = Palettes.CurrentId;

        // The place of each document color in the picture palette, which has no shades.
        var places = new int[Document.Palette.Count];
        var next = 0;
        for (var i = 0; i < places.Length; i++)
        {
            places[i] = shades.ContainsKey(i) ? -1 : next++;
        }

        _colorOrigins = new ColorOrigin?[places.Length];
        for (var i = 0; i < places.Length; i++)
        {
            _colorOrigins[i] = shades.TryGetValue(i, out var source) ? new ColorOrigin(id, places[source], IsShade: true) : new ColorOrigin(id, places[i]);
        }

        ClampBrush();
    }

    // The shades of the document, each with the document color it is made from, as a project keeps them.
    private Dictionary<int, int> Shades()
    {
        var shades = new Dictionary<int, int>();
        for (var i = 0; i < Document.Palette.Count; i++)
        {
            if (ColorOriginOf(i) is { IsShade: true } shade && SourceOf(shade) is >= 0 and var source)
            {
                shades[i] = source;
            }
        }

        return shades;
    }

    // The document color a shade is made from, or -1 when the document does not have that color any more.
    private int SourceOf(ColorOrigin shade) =>
        shade.Palette == _documentColors ? shade.Index : Array.IndexOf(_colorOrigins, shade with { IsShade = false });

    /// <summary>
    /// The document color an eraser stroke paints with: the canvas color (<see cref="CanvasColor"/>), or the brush's background when
    /// no cell is empty (when it has been painted; otherwise color 0). Taken once at the start of a stroke, because finding the canvas color reads every cell.
    /// </summary>
    public byte EraseColor() => CanvasColor is { } color ? Document.Palette.Nearest(color) : (byte)(DocumentColorOf(Brush.Background) ?? 0);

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

    /// <summary>
    /// The index of the document's copy of a tile (same name and pixels) that belongs to the tileset with id <paramref name="origin"/>,
    /// or that no tileset has claimed yet; -1 if there is none.
    /// </summary>
    private int DocumentTileOf(Tile tile, Guid origin)
    {
        var tiles = Document.Tileset;
        for (var i = 0; i < tiles.Count; i++)
        {
            if (tiles[i] == tile && (OriginOf(i) ?? origin) == origin)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The id of the tileset that a document tile belongs to, or null when no tileset has claimed it yet.</summary>
    private Guid? OriginOf(int documentTile) => documentTile < _origins.Length ? _origins[documentTile] : null;

    private void Claim(int documentTile, Guid origin)
    {
        if (OriginOf(documentTile) == origin)
        {
            return;
        }

        var origins = new Guid?[Math.Max(_origins.Length, documentTile + 1)];
        _origins.CopyTo(origins, 0);
        origins[documentTile] = origin;
        _origins = origins;
    }

    // Every tile of a document just converted with the tileset of that id belongs to it.
    private void ClaimAll(Guid origin) => _origins = [.. Enumerable.Repeat<Guid?>(origin, Document.Tileset.Count)];

    private static int IndexIn(Tileset tiles, Tile tile)
    {
        for (var i = 0; i < tiles.Count; i++)
        {
            if (tiles[i] == tile)
            {
                return i;
            }
        }

        return -1;
    }

    // A tile can join the document when it has the size of the document's tiles and there is room.
    private void CheckCanAdd(Tile tile)
    {
        var tiles = Document.Tileset;
        if (tile.Mask.Width != tiles.Width || tile.Mask.Height != tiles.Height)
        {
            throw new InvalidOperationException(
                $"This tileset has {tile.Mask.Width} x {tile.Mask.Height} tiles and the drawing {tiles.Width} x {tiles.Height}; a drawing takes tiles of one size.");
        }

        if (tiles.Count >= Tileset.MaxTiles)
        {
            throw new InvalidOperationException($"The drawing uses {Tileset.MaxTiles} different tiles, the most it can hold.");
        }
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
            var palette = Palettes.Ids.ToList().IndexOf(origin.Palette);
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
        FinishConversion();
    }

    // The document is a picture just converted: the tiles belong to the tileset shown, the colors are the picture palette, and the
    // empty cells get their texture.
    private void FinishConversion()
    {
        _sourceSize = _picture is var (_, picture) ? (picture.Width, picture.Height) : null;
        ClaimAll(Library.CurrentId);
        TakePicturePalette(ImmutableDictionary<int, int>.Empty);
        if (AutoFillBlanks && Shapes().Count > 0)
        {
            Fill(EmptyCells(), ShapesToFillWith());
        }

        _freshConversion = true;
    }

    /// <summary>Converts the source picture again (after a change of the tiles or the preprocessing), as one undo step.</summary>
    public void Reconvert() => ReconvertWith(() => { });

    /// <summary>
    /// Sets the grid, as one undo step: the source picture is converted again (rows null to follow the picture's proportions), or
    /// a drawing without one is resized (<see cref="ResizeDocument"/>; rows null to keep them).
    /// </summary>
    public void ConvertToGrid(int columns, int? rows)
    {
        if (SourceImage is null)
        {
            ResizeDocument(columns, rows ?? Document.Rows);
            (Columns, Rows) = (columns, rows);
            return;
        }

        ReconvertWith(() => (Columns, Rows) = (columns, rows));
    }

    /// <summary>
    /// Picks a new palette of at most <paramref name="count"/> colors from the source picture and converts it again, as one undo
    /// step. Without a picture, the count is used for the next one opened.
    /// </summary>
    public void ConvertToColors(int count)
    {
        void Change() => (PaletteSize, KeepPalette, SampledPalette) = (count, false, false);
        if (SourceImage is null)
        {
            Change();
            return;
        }

        ReconvertWith(Change);
    }

    // Converts again with other settings. The undo step has the settings from before, and a conversion that fails (the picture is
    // gone, or too many samples) leaves them as they were.
    private void ReconvertWith(Action change)
    {
        if (SourceImage is null)
        {
            throw new InvalidOperationException("There is no picture to convert; use 'open <picture>' first.");
        }

        var before = Files();
        TileDocument converted;
        try
        {
            change();
            converted = InSameDrawing(Convert(LoadPicture(SourceImage)));
        }
        catch
        {
            SetFiles(before);
            throw;
        }

        Replace(converted, before);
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
        _sourceSize = null;
        ProjectPath = full;
        SourceImage = project.SourceImage;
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

    /// <summary>
    /// Loads a tileset from a <c>.tiles</c> file or a folder of tile pictures. With a source picture, the picture is converted again;
    /// without one, the cells keep their tile numbers.
    /// </summary>
    public void LoadTiles(string path, string pattern) =>
        UseTileset(Directory.Exists(path) ? TileImages.ReadFolder(path, pattern) : ProjectFile.LoadTileset(path));

    /// <summary>Adds the built-in tiles as a new tileset (see <see cref="UseTileset"/>).</summary>
    public void ResetTiles() => UseTileset(BuiltInTiles.Create());

    /// <summary>Adds the built-in letters and digits (space, A-Z, 0-9) as a new tileset (see <see cref="UseTileset"/>).</summary>
    public void AddLetters() => UseTileset(BuiltInTiles.Letters());

    /// <summary>
    /// Starts with the tilesets saved from the last run, before anything is done: no undo step, and the document, still empty,
    /// takes the selected tileset's tiles.
    /// </summary>
    public void StartWith(TilesetLibrary library)
    {
        ArgumentNullException.ThrowIfNull(library);
        Library = library;
        Document = new TileDocument(library.Current, Document.Palette, Document.Columns, Document.Rows);
        _origins = [];
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>
    /// Adds a tileset to the library and selects it, as one undo step. With a source picture, the picture is converted again with
    /// it; without one, the document is not changed.
    /// </summary>
    public void UseTileset(Tileset tileset)
    {
        ArgumentNullException.ThrowIfNull(tileset);
        var library = Library.Add(tileset);
        if (SourceImage is not null)
        {
            var converted = InSameDrawing(Convert(LoadPicture(SourceImage), tileset));
            Checkpoint();
            Library = library;
            Document = converted;
            FinishConversion();
        }
        else
        {
            Checkpoint(markDirty: false);
            Library = library;
        }

        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>Selects another tileset (no undo step: only what the panel offers changes).</summary>
    public void SelectTileset(int index)
    {
        Library = Library.Select(index);
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>Selects the next (1) or previous (-1) tileset, going round at the ends.</summary>
    public void StepTileset(int step)
    {
        Library = Library.Step(step);
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>Adds a copy of the selected tileset and selects it, as one undo step, so it can be changed and the original kept.</summary>
    public void CopyTileset()
    {
        var library = Library.Add(Tiles);
        Checkpoint(markDirty: false);
        Library = library;
        AppearanceChanged?.Invoke();
    }

    /// <summary>
    /// Generates a tileset for the source picture (<see cref="TileGenerator"/>, from <see cref="PreviewSamples"/> and the palette
    /// the next conversion uses), adds it to the library and selects it, as one undo step. The document is not changed.
    /// </summary>
    /// <param name="count">How many tiles to make, at most.</param>
    /// <param name="variety">How many pixels every two tiles differ by at least.</param>
    /// <returns>The tileset made.</returns>
    public Tileset GenerateTileset(int count, int variety)
    {
        if (Tiles.Width * Tiles.Height > TileGenerator.MaxPixels)
        {
            throw new InvalidOperationException(
                $"Tiles of {Tiles.Width} x {Tiles.Height} pixels are too large to generate; at most {TileGenerator.MaxPixels} pixels a tile.");
        }

        var samples = PreviewSamples() ?? throw new InvalidOperationException("There is no picture to make tiles for; use 'open <picture>' first.");
        var palette = Options().Palette ?? PaletteFitter.Fit(samples.Pixels, Math.Min(PaletteSize, MaxColors));
        var tileset = TileGenerator.Generate(samples, Tiles.Width, Tiles.Height, palette, count, variety);
        var library = Library.Add(tileset);
        Checkpoint(markDirty: false);
        Library = library;
        ClampBrush();
        AppearanceChanged?.Invoke();
        return tileset;
    }

    /// <summary>Deletes the selected tileset, as one undo step; the document keeps any tiles it uses from it.</summary>
    public void DeleteTileset()
    {
        var library = Library.RemoveCurrent();
        Checkpoint(markDirty: false);
        Library = library;
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>
    /// Replaces a tile of the selected tileset, and the document's copy of it that this tileset painted (or that no tileset has
    /// claimed yet), so cells painted with it change too; cells painted from other tilesets keep their shapes. A tile-editor stroke
    /// remembers the document once (<paramref name="checkpoint"/> on its first change).
    /// </summary>
    public void SetTile(int index, Tile tile, bool checkpoint = true)
    {
        ArgumentNullException.ThrowIfNull(tile);
        var old = Tiles[index];
        var copy = DocumentTileOf(old, Library.CurrentId);
        if (checkpoint)
        {
            // A tile the drawing does not use changes the tileset only, which leaves the document as saved.
            Checkpoint(markDirty: copy >= 0);
        }

        Library = Library.ReplaceCurrent(Tiles.Replace(index, tile));
        if (copy >= 0)
        {
            Document.Tileset = Document.Tileset.Replace(copy, tile);
            Claim(copy, Library.CurrentId);
        }

        AppearanceChanged?.Invoke();
    }

    /// <summary>Adds an empty tile to the selected tileset and returns its index.</summary>
    public int AddTile(string name)
    {
        var tileset = Tiles;
        EnsureRoomForTile();
        Checkpoint(markDirty: false);
        Library = Library.ReplaceCurrent(tileset.Add(new Tile(UniqueTileName(name), TileMask.Empty(tileset.Width, tileset.Height))));
        AppearanceChanged?.Invoke();
        return Tiles.Count - 1;
    }

    /// <summary>
    /// Adds a copy of a tile (from any tileset) at the end of the selected tileset and makes it the brush tile, as one undo step;
    /// the document is not changed.
    /// </summary>
    /// <returns>The index of the new tile.</returns>
    public int AddTile(Tile tile)
    {
        ArgumentNullException.ThrowIfNull(tile);
        var tileset = Tiles;
        EnsureRoomForTile();
        if (tile.Mask.Width != tileset.Width || tile.Mask.Height != tileset.Height)
        {
            throw new InvalidOperationException(
                $"Tile '{tile.Name}' is {tile.Mask.Width} x {tile.Mask.Height} pixels; this tileset takes tiles of {tileset.Width} x {tileset.Height}.");
        }

        Checkpoint(markDirty: false);
        Library = Library.ReplaceCurrent(tileset.Add(tile with { Name = UniqueTileName(tile.Name) }));
        Brush = Brush with { Tile = Tiles.Count - 1 };
        AppearanceChanged?.Invoke();
        return Tiles.Count - 1;
    }

    /// <summary>
    /// Deletes a tile of the selected tileset, as one undo step. The drawing keeps any copy of it, so no cell changes; the brush
    /// stays on its tile, or takes the tile now in the deleted tile's place.
    /// </summary>
    public void DeleteTile(int index)
    {
        var tileset = Tiles.Remove(index);
        Checkpoint(markDirty: false);
        Library = Library.ReplaceCurrent(tileset);
        Brush = Brush with { Tile = Math.Min(Brush.Tile > index ? Brush.Tile - 1 : Brush.Tile, Tiles.Count - 1) };
        AppearanceChanged?.Invoke();
    }

    /// <summary>
    /// Puts a copy of a tile of the selected tileset right after it, named "&lt;name&gt; copy" (with a number when that name is taken)
    /// so the two stay apart, and makes it the brush tile, as one undo step.
    /// </summary>
    /// <returns>The index of the copy.</returns>
    public int DuplicateTile(int index)
    {
        var tileset = Tiles;
        EnsureRoomForTile();
        var tile = tileset[index];
        Checkpoint(markDirty: false);
        Library = Library.ReplaceCurrent(tileset.Add(tile with { Name = UniqueTileName($"{tile.Name} copy") }).Move(tileset.Count, index + 1));
        Brush = Brush with { Tile = index + 1 };
        AppearanceChanged?.Invoke();
        return index + 1;
    }

    /// <summary>Moves a tile of the selected tileset to another place, as one undo step; the brush stays on its tile.</summary>
    public void MoveTile(int from, int to)
    {
        if (from == to)
        {
            return;
        }

        var tileset = Tiles.Move(from, to);
        Checkpoint(markDirty: false);
        Library = Library.ReplaceCurrent(tileset);
        var brush = Brush.Tile;
        Brush = Brush with
        {
            Tile = brush == from ? to
                : from < to && brush > from && brush <= to ? brush - 1
                : to < from && brush >= to && brush < from ? brush + 1
                : brush,
        };
        AppearanceChanged?.Invoke();
    }

    private void EnsureRoomForTile()
    {
        if (Tiles.Count >= Tileset.MaxTiles)
        {
            throw new InvalidOperationException($"A tileset holds at most {Tileset.MaxTiles} tiles.");
        }
    }

    // The drawing tells tiles apart by name and pixels, so a tile added to a tileset gets a name no tile of it has: the name
    // given, or with " 2", " 3", ... added. Two equal tiles would share the drawing's copy, and editing one would change the other.
    private string UniqueTileName(string name)
    {
        var names = Tiles.Tiles.Select(tile => tile.Name).ToHashSet(StringComparer.Ordinal);
        var unique = name;
        for (var number = 2; names.Contains(unique); number++)
        {
            unique = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{name} {number}");
        }

        return unique;
    }

    /// <summary>Changes the outline of the tiles (one undo step).</summary>
    public void SetOutline(TileOutline outline, bool checkpoint = true)
    {
        ArgumentNullException.ThrowIfNull(outline);
        if (outline == Document.Outline)
        {
            return;
        }

        MarkChangedKeptByConverting(checkpoint);
        Document.Outline = outline;
        AppearanceChanged?.Invoke();
    }

    /// <summary>
    /// The canvas color: the color most empty cells show (see <see cref="RecolorEmpty"/>), or null when no cell is empty. A drawing
    /// is painted on it; in a converted picture it is the color of the largest flat area.
    /// </summary>
    public uint? CanvasColor
    {
        get
        {
            var document = Document;
            var counts = new Dictionary<uint, int>();
            uint? best = null;
            var bestCount = 0;
            for (var row = 0; row < document.Rows; row++)
            {
                for (var column = 0; column < document.Columns; column++)
                {
                    var cell = document[column, row];
                    if (!IsEmpty(cell))
                    {
                        continue;
                    }

                    var color = document.Palette[cell.Background];
                    var count = counts[color] = counts.GetValueOrDefault(color) + 1;
                    if (count > bestCount)
                    {
                        (best, bestCount) = (color, count);
                    }
                }
            }

            return best;
        }
    }

    /// <summary>True when a cell shows no tile shape: the tile has no set pixels, or the cell's two colors look the same.</summary>
    public bool IsEmpty(TileCell cell) =>
        Document.Tileset[cell.Tile].Mask.SetCount == 0 || Document.Palette[cell.Foreground] == Document.Palette[cell.Background];

    /// <summary>
    /// Gives the empty cells in the canvas color (<see cref="CanvasColor"/>) another color, as one undo step. When those cells use
    /// one palette color that no other cell uses, that palette color is changed; otherwise the cells get the new color, which is
    /// added to the palette when it is not in it (see <see cref="RecolorEmpty"/>). So changing it again does not add more colors.
    /// </summary>
    /// <returns>The number of cells changed.</returns>
    /// <exception cref="InvalidOperationException">The color is new and the palette is full.</exception>
    public int SetCanvasColor(uint color)
    {
        color &= 0xFFFFFF;
        if (CanvasColor is not { } old || old == color)
        {
            return 0;
        }

        var document = Document;
        var palette = document.Palette;
        var canvasIndexes = new HashSet<int>();
        var otherIndexes = new HashSet<int>();
        var count = 0;
        for (var row = 0; row < document.Rows; row++)
        {
            for (var column = 0; column < document.Columns; column++)
            {
                var cell = document[column, row];
                if (IsEmpty(cell) && palette[cell.Background] == old)
                {
                    canvasIndexes.Add(cell.Foreground);
                    canvasIndexes.Add(cell.Background);
                    count++;
                }
                else
                {
                    otherIndexes.Add(cell.Foreground);
                    otherIndexes.Add(cell.Background);
                }
            }
        }

        if (canvasIndexes.Count == 1 && !otherIndexes.Overlaps(canvasIndexes) && !palette.Colors.Contains(color))
        {
            Checkpoint();
            Document.Palette = palette.With(canvasIndexes.First(), color);
            SetColorOrigin(canvasIndexes.First(), null);
            AppearanceChanged?.Invoke();
            return count;
        }

        return RecolorEmpty(color, old);
    }

    /// <summary>
    /// Gives every empty cell one color, as one undo step. A cell is empty when it shows no tile shape: the tile has no set pixels,
    /// or the cell's two colors are the same. A color that is not in the palette is added to it.
    /// </summary>
    /// <param name="color">The new color, as 0xRRGGBB.</param>
    /// <param name="only">Change only the empty cells that show this color now; null for all of them.</param>
    /// <returns>The number of cells changed.</returns>
    /// <exception cref="InvalidOperationException">The color is new and the palette is full.</exception>
    public int RecolorEmpty(uint color, uint? only)
    {
        var document = Document;
        var palette = document.Palette;
        var matches = new List<(int Column, int Row)>();
        for (var row = 0; row < document.Rows; row++)
        {
            for (var column = 0; column < document.Columns; column++)
            {
                var cell = document[column, row];
                if (IsEmpty(cell) && (only is null || palette[cell.Background] == only))
                {
                    matches.Add((column, row));
                }
            }
        }

        if (matches.Count == 0)
        {
            return 0;
        }

        // Not a shade, which would change with its color and the offset.
        color &= 0xFFFFFF;
        var index = Enumerable.Range(0, palette.Count).FirstOrDefault(i => palette[i] == color && ColorOriginOf(i) is not { IsShade: true }, -1);
        if (index < 0 && palette.Count >= MaxColors)
        {
            throw new InvalidOperationException($"The palette is full ({MaxColors} colors); use a color that is in it.");
        }

        Checkpoint();
        if (index < 0)
        {
            document.Palette = new Palette([.. palette.Colors, color]);
            index = palette.Count;
            AppearanceChanged?.Invoke();
        }

        foreach (var (column, row) in matches)
        {
            document[column, row] = document[column, row] with { Foreground = (byte)index, Background = (byte)index };
        }

        return matches.Count;
    }

    /// <summary>
    /// Gives every empty cell (<see cref="IsEmpty"/>) a random tile, as one undo step, for a faint texture on flat areas: the
    /// background stays the color the cell shows, and the foreground is a shade of it (<see cref="ColorMath.Shade"/>). The tiles
    /// are those of the tileset shown that converting uses and that have a shape (set and clear pixels). A shade belongs to the
    /// palette color it is made from, and follows when that color changes. A drawing with no room for a shade uses the nearest
    /// color it has.
    /// </summary>
    /// <returns>The number of cells filled.</returns>
    /// <exception cref="InvalidOperationException">The tileset shown has no tile with a shape that the drawing can take.</exception>
    public int FillBlanks()
    {
        var blanks = EmptyCells();
        if (blanks.Count == 0)
        {
            return 0;
        }

        var shapes = ShapesToFillWith();
        Checkpoint();
        Fill(blanks, shapes);
        return blanks.Count;
    }

    private List<(int Column, int Row)> EmptyCells()
    {
        var document = Document;
        var blanks = new List<(int Column, int Row)>();
        for (var row = 0; row < document.Rows; row++)
        {
            for (var column = 0; column < document.Columns; column++)
            {
                if (IsEmpty(document[column, row]))
                {
                    blanks.Add((column, row));
                }
            }
        }

        return blanks;
    }

    private void Fill(List<(int Column, int Row)> blanks, List<Tile> shapes)
    {
        var document = Document;
        var places = new Dictionary<Tile, int>();
        var shades = new Dictionary<byte, byte>();
        foreach (var (column, row) in blanks)
        {
            var tile = shapes[_random.Next(shapes.Count)];
            if (!places.TryGetValue(tile, out var place))
            {
                place = DocumentTileOf(tile, Library.CurrentId);
                if (place < 0)
                {
                    place = document.Tileset.Count;
                    document.Tileset = document.Tileset.Add(tile);
                }

                Claim(place, Library.CurrentId);
                places[tile] = place;
            }

            var background = document[column, row].Background;
            if (!shades.TryGetValue(background, out var shade))
            {
                shades[background] = shade = ShadeOf(background);
            }

            document[column, row] = new TileCell(place, shade, background);
        }

        AppearanceChanged?.Invoke();
    }

    // The tiles used that have a shape: set and clear pixels.
    private List<Tile> Shapes() =>
        [.. Tiles.Tiles.Take(UsedTiles).Where(tile => tile.Mask.SetCount > 0 && tile.Mask.SetCount < Tiles.Width * Tiles.Height)];

    // The tiles FillBlanks picks from: those in the document, and as many others as it has room for.
    private List<Tile> ShapesToFillWith()
    {
        var shapes = Shapes();
        if (shapes.Count == 0)
        {
            throw new InvalidOperationException("The tiles used have no shape to fill with; show another tileset.");
        }

        var room = Tileset.MaxTiles - Document.Tileset.Count;
        var usable = shapes.Where(tile => DocumentTileOf(tile, Library.CurrentId) >= 0 || room-- > 0).ToList();
        if (usable.Count == 0 || Tiles.Width != Document.Tileset.Width || Tiles.Height != Document.Tileset.Height)
        {
            CheckCanAdd(shapes[0]);
        }

        return usable;
    }

    /// <summary>The number of colors of the document, without the shades its empty cells were filled with.</summary>
    public int DocumentColorCount => Enumerable.Range(0, Document.Palette.Count).Count(i => ColorOriginOf(i) is not { IsShade: true });

    private static IReadOnlyDictionary<int, int> ShadesOf(TileProject project) => project.Shades ?? GuessShades(project.Document, project.ShadeOffset);

    // The shades in a project file that does not say which colors they are: those at the end of the palette, where FillBlanks adds
    // them, each known by its use, since it is drawn only on the color it is the shade of.
    private static Dictionary<int, int> GuessShades(TileDocument document, double offset)
    {
        var palette = document.Palette;
        var usedOn = new Dictionary<int, HashSet<int>>();
        var backgrounds = new HashSet<int>();
        foreach (var cell in document.Cells)
        {
            backgrounds.Add(cell.Background);
            if (!usedOn.TryGetValue(cell.Foreground, out var on))
            {
                usedOn[cell.Foreground] = on = [];
            }

            on.Add(cell.Background);
        }

        var sources = new List<int>();
        for (var i = palette.Count - 1; i > 0; i--)
        {
            if (backgrounds.Contains(i) || !usedOn.TryGetValue(i, out var on) || on.Count != 1 || ColorMath.Shade(palette[on.First()], offset) != palette[i])
            {
                break;
            }

            sources.Insert(0, on.First());
        }

        // A color that a shade is made from stays a color of the palette.
        while (sources.Exists(source => source >= palette.Count - sources.Count))
        {
            sources.RemoveAt(0);
        }

        var first = palette.Count - sources.Count;
        return sources.Index().ToDictionary(shade => first + shade.Index, shade => shade.Item);
    }

    private static Palette PaletteWithoutShades(Palette palette, IReadOnlyDictionary<int, int> shades) =>
        new(palette.Colors.Where((_, i) => !shades.ContainsKey(i)));

    private static Palette PaletteOf(TileProject project) => PaletteWithoutShades(project.Document.Palette, ShadesOf(project));

    // The document color that is the shade of another one, added when there is none yet; when the document is full of colors, the
    // color nearest to the shade that looks different.
    private byte ShadeOf(byte color)
    {
        var palette = Document.Palette;
        var shade = ColorMath.Shade(palette[color], ShadeOffset);
        var origin = ColorOriginOf(color) is { IsShade: false } owner ? owner with { IsShade = true } : new ColorOrigin(_documentColors, color, IsShade: true);
        for (var i = 0; i < palette.Count; i++)
        {
            if (palette[i] == shade && ColorOriginOf(i) == origin)
            {
                return (byte)i;
            }
        }

        if (palette.Count >= MaxColors)
        {
            return (byte)Enumerable.Range(0, palette.Count)
                .Where(i => palette[i] != palette[color])
                .DefaultIfEmpty(color)
                .MinBy(i => ColorMath.Distance(palette[i], shade));
        }

        Document.Palette = new Palette([.. palette.Colors, shade]);
        SetColorOrigin(palette.Count, origin);
        return (byte)palette.Count;
    }

    /// <summary>
    /// Takes the palette from another picture (the colors that represent it best, as many as <see cref="PaletteSize"/>) or project
    /// (its palette as it is) as the picture palette, selected and kept. Only colors change: the cells painted from the picture
    /// palette or from the palette shown get the nearest colors of the new one (and belong to the picture palette from then on),
    /// so tiles placed or edited by hand stay as they are; a saved palette itself is not changed, and cells painted from the other
    /// palettes keep their colors. One undo step.
    /// </summary>
    /// <param name="path">A picture or a <c>.tmonk</c> project.</param>
    /// <returns>The number of colors taken.</returns>
    public int UsePaletteFrom(string path)
    {
        var full = Path.GetFullPath(path);
        var palette = Path.GetExtension(full).Equals(".tmonk", StringComparison.OrdinalIgnoreCase)
            ? PaletteOf(ProjectFile.Load(full))
            : PaletteFitter.Fit(ImageFile.Load(full).Pixels, Math.Min(PaletteSize, MaxColors));
        if (palette.Count > MaxColors)
        {
            throw new InvalidDataException($"That palette has {palette.Count} colors; the app shows at most {MaxColors}.");
        }

        Checkpoint();
        var oldPicture = Palettes.Picture is { } picture ? Palettes.Ids[picture] : (Guid?)null;
        var shown = Palettes.CurrentId;
        Palettes = Palettes.WithPicture(palette);
        var pictureId = Palettes.CurrentId;
        var before = Document.Palette;
        var origins = _colorOrigins;
        var colors = before.Colors.ToArray();
        var changed = new bool[colors.Length];
        for (var i = 0; i < colors.Length; i++)
        {
            if (ColorOriginOf(i) is { } origin && (origin.Palette == shown || origin.Palette == oldPicture))
            {
                // A shade follows the color it is a shade of, so it stays a shade of the new color of those cells.
                var source = origin.IsShade ? Array.IndexOf(origins, origin with { IsShade = false }) : i;
                var taken = new ColorOrigin(pictureId, palette.Nearest(before[source < 0 ? i : source]), origin.IsShade);
                colors[i] = taken.ColorIn(palette, ShadeOffset);
                SetColorOrigin(i, taken);
                changed[i] = true;
            }
        }

        Document.Palette = new Palette(colors);

        // Two colors can become the same; a tile with a shape then gets a different foreground, so the shape stays visible.
        var tiles = Document.Tileset;
        for (var row = 0; row < Document.Rows; row++)
        {
            for (var column = 0; column < Document.Columns; column++)
            {
                var cell = Document[column, row];
                if (changed[cell.Foreground] || changed[cell.Background])
                {
                    Document[column, row] = cell.WithVisibleShape(tiles[cell.Tile].Mask, Document.Palette);
                }
            }
        }

        ClampBrush();
        AppearanceChanged?.Invoke();
        KeepPalette = true;
        SampledPalette = true;
        return palette.Count;
    }

    /// <summary>
    /// Changes every color of the selected palette at once, in OKLCH (see <see cref="ColorMath.Adjust"/>), as one undo step, with
    /// the cells painted from it. The interface colors and the outline color are not part of it.
    /// </summary>
    /// <param name="lightness">The change of lightness in percent points (10 is a clear step).</param>
    /// <param name="saturation">The change of saturation in percent (-20 is a fifth less, -100 gray).</param>
    /// <param name="hue">The turn of the hue in degrees.</param>
    /// <param name="brightness">The change of brightness in percent (<see cref="ColorMath.AdjustTone"/>).</param>
    /// <param name="contrast">The change of contrast in percent, from the palette's average lightness.</param>
    public void AdjustPalette(double lightness, double saturation, double hue, double brightness = 0, double contrast = 0) =>
        AdjustPaletteFrom(Colors, new PaletteChange(saturation, hue, lightness, brightness, contrast), checkpoint: true);

    /// <summary>
    /// Sets the palette to <paramref name="from"/> changed by the given amounts. A row of clicks on the panel's buttons passes
    /// the palette from before the first click and the total so far, so the colors are computed once from it (no rounding builds
    /// up, and going back to 0 gives the colors back exactly), and only the first click is an undo step.
    /// </summary>
    public void AdjustPaletteFrom(Palette from, PaletteChange change, bool checkpoint)
    {
        ArgumentNullException.ThrowIfNull(from);
        if (checkpoint)
        {
            Checkpoint(markDirty: OwnsColors());
        }

        // Lightness, saturation and hue first, then the brightness; the contrast spreads from the average lightness after them.
        var adjusted = from.Map(c => ColorMath.AdjustTone(
            ColorMath.Adjust(c, change.Lightness / 100, change.Saturation, change.Hue), change.Brightness, 0, 0));
        if (change.Contrast != 0)
        {
            var middle = adjusted.Colors.Average(c => ColorMath.ToOklch(c).L);
            adjusted = adjusted.Map(c => ColorMath.AdjustTone(c, 0, change.Contrast, middle));
        }

        ChangeColors(adjusted, checkpoint: false);
    }

    /// <summary>Sets the selected palette to <paramref name="palette"/> as it is (the palette buttons' reset to the original).</summary>
    public void UsePalette(Palette palette, bool checkpoint)
    {
        ArgumentNullException.ThrowIfNull(palette);
        if (checkpoint)
        {
            Checkpoint(markDirty: OwnsColors());
        }

        ChangeColors(palette, checkpoint: false);
    }

    /// <summary>Changes one color of the selected palette, and the cells painted with it, as one undo step.</summary>
    public void SetColor(int index, uint color) => ChangeColors(Colors.With(index, color), checkpoint: true);

    // Replaces the selected palette and the document colors painted from it. A change of the picture palette keeps it for
    // converting; a change of a palette no cell was painted from leaves the document as saved.
    private void ChangeColors(Palette palette, bool checkpoint)
    {
        var owned = OwnsColors();
        if (checkpoint)
        {
            Checkpoint(markDirty: owned);
        }

        var id = Palettes.CurrentId;
        Palettes = Palettes.ReplaceCurrent(palette);
        if (owned)
        {
            var colors = Document.Palette.Colors.ToArray();
            for (var i = 0; i < colors.Length; i++)
            {
                if (ColorOriginOf(i) is { } origin && origin.Palette == id)
                {
                    if (origin.Index < palette.Count)
                    {
                        colors[i] = origin.ColorIn(palette, ShadeOffset);
                    }
                    else
                    {
                        SetColorOrigin(i, null);
                    }
                }
            }

            Document.Palette = new Palette(colors);
            IsDirty = true;
        }

        if (Palettes.PictureSelected)
        {
            KeepPalette = true;
        }

        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    // True when a document color was painted from the selected palette.
    private bool OwnsColors()
    {
        for (var i = 0; i < Document.Palette.Count; i++)
        {
            if (ColorOriginOf(i) is { } origin && origin.Palette == Palettes.CurrentId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Starts with the palettes saved from the last run, before anything is done: no undo step, and the document, still empty,
    /// takes the selected palette's colors.
    /// </summary>
    public void StartWith(PaletteLibrary palettes)
    {
        ArgumentNullException.ThrowIfNull(palettes);
        Palettes = palettes;
        Document.Palette = palettes.Current;
        OwnAllColors();
        ClampBrush();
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
        Document = new TileDocument(Tiles, Colors, 80, 30);
        _origins = [];
        OwnAllColors();
        ProjectPath = null;
        SourceImage = null;
        Columns = 120;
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
        Brush = new Brush(1, 1, 0, BrushMode.All);
        OtherPixelColor = null;
        ClampBrush();
        IsDirty = false;
        _freshConversion = false;
        AppearanceChanged?.Invoke();
    }

    /// <summary>Selects another palette (no undo step: only what the panel offers changes).</summary>
    public void SelectPalette(int index)
    {
        Palettes = Palettes.Select(index);
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>Selects the next (1) or previous (-1) palette, going round at the ends.</summary>
    public void StepPalette(int step)
    {
        Palettes = Palettes.Step(step);
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>Adds a copy of the selected palette as a saved palette and selects it, as one undo step.</summary>
    public void CopyPalette()
    {
        var palettes = Palettes.Add(Colors);
        Checkpoint(markDirty: false);
        Palettes = palettes;
        AppearanceChanged?.Invoke();
    }

    /// <summary>Deletes the selected palette, as one undo step; the document keeps the colors it painted.</summary>
    public void DeletePalette()
    {
        var palettes = Palettes.RemoveCurrent();
        Checkpoint(markDirty: false);
        if (Palettes.PictureSelected)
        {
            // Without a picture palette there is nothing to keep: the next conversion fits a palette.
            KeepPalette = false;
            SampledPalette = false;
        }

        Palettes = palettes;
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>
    /// The rows a grid of <paramref name="columns"/> gets: from the picture's proportions when the picture's size is known and the
    /// rows follow it, otherwise in proportion to the drawing now. A picture is converted with the tileset shown, whose tiles can
    /// have another size than those of the drawing.
    /// </summary>
    public int RowsForColumns(int columns)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        var tiles = SourceImage is null ? Document.Tileset : Tiles;
        if (SourceImage is not null && Rows is null && _sourceSize is var (width, height))
        {
            return TileConverter.RowsFor(width, height, columns, tiles);
        }

        var rows = (int)Math.Round(
            (double)Document.Pixels.Height * columns * tiles.Width / ((double)Document.Pixels.Width * tiles.Height), MidpointRounding.AwayFromZero);
        return Math.Clamp(rows, 1, TileDocument.MaxSize);
    }

    /// <summary>
    /// Gives the grid <paramref name="columns"/> columns (rows from <see cref="RowsForColumns"/>), as one undo step. With a source
    /// picture, the picture is converted again, which replaces cells changed by hand; without one, the cells are scaled
    /// (<see cref="ScaleDocument"/>).
    /// </summary>
    public void Resample(int columns)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(columns, TileDocument.MaxSize);
        var rows = RowsForColumns(columns);
        if (SourceImage is null)
        {
            ScaleDocument(columns, rows);
            return;
        }

        ConvertToGrid(columns, Rows is null ? null : rows);
    }

    /// <summary>
    /// Gives a drawing a new grid size by scaling the cells: each new cell takes the old cell at the same place, so cells repeat
    /// when the grid grows and some are left out when it shrinks. One undo step.
    /// </summary>
    private void ScaleDocument(int columns, int rows)
    {
        var old = Document;
        var scaled = new TileDocument(old.Tileset, old.Palette, columns, rows);
        for (var y = 0; y < rows; y++)
        {
            for (var x = 0; x < columns; x++)
            {
                scaled[x, y] = old[x * old.Columns / columns, y * old.Rows / rows];
            }
        }

        Replace(InSameDrawing(scaled));
    }

    /// <summary>Gives a document without a source picture a new size, keeping the cells at the top-left; new cells are tile 0.</summary>
    public void ResizeDocument(int columns, int rows)
    {
        var resized = new TileDocument(Document.Tileset, Document.Palette, columns, rows);
        for (var y = 0; y < Math.Min(rows, Document.Rows); y++)
        {
            for (var x = 0; x < Math.Min(columns, Document.Columns); x++)
            {
                resized[x, y] = Document[x, y];
            }
        }

        Replace(InSameDrawing(resized));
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

    /// <summary>
    /// The picture scaled to the grid, before any preprocessing, or null without a source picture. Kept until the picture, the
    /// grid or the tile size changes.
    /// </summary>
    /// <exception cref="IOException">The picture cannot be read.</exception>
    /// <exception cref="InvalidDataException">The picture is not a picture the app reads.</exception>
    private RgbImage? SourceSamples()
    {
        if (SourceImage is null)
        {
            return null;
        }

        var picture = _picture is var (path, cached) && path == SourceImage ? cached : LoadPicture(SourceImage);
        var key = (picture, Columns, Rows, Tiles.Width, Tiles.Height);
        if (_sourceSamples is null || _sourceKey != key)
        {
            _sourceSamples = TileConverter.Samples(picture, Tiles, Options() with { Preprocessing = default });
            _sourceKey = key;
        }

        return _sourceSamples;
    }

    /// <summary>
    /// The samples a conversion fits the tiles to (<see cref="SourceSamples"/> with <see cref="Preprocessing"/>, or with other
    /// settings, as tried in the color editor), or null without a source picture. Kept until the samples or settings change.
    /// </summary>
    /// <param name="settings">Settings to use instead of <see cref="Preprocessing"/>.</param>
    /// <exception cref="IOException">The picture cannot be read.</exception>
    /// <exception cref="InvalidDataException">The picture is not a picture the app reads.</exception>
    public RgbImage? PreviewSamples(Preprocessing? settings = null)
    {
        if (SourceSamples() is not { } source)
        {
            return null;
        }

        var key = (source, settings ?? Preprocessing);
        if (_previewSamples is null || _previewKey != key)
        {
            _previewSamples = TileConverter.Preprocess(source, key.Item2);
            _previewKey = key;
        }

        return _previewSamples;
    }

    /// <summary>The picture's own color of a sample (before preprocessing), or null outside the samples or without a picture.</summary>
    public uint? SourceColorAt(int x, int y) =>
        SourceSamples() is { } source && x >= 0 && y >= 0 && x < source.Width && y < source.Height ? source[x, y] : null;

    private RgbImage LoadPicture(string path)
    {
        var picture = ImageFile.Load(path);
        _picture = (path, picture);
        return picture;
    }

    private ConversionOptions Options() => new()
    {
        Columns = Columns,
        Rows = Rows,
        PaletteSize = Math.Min(PaletteSize, MaxColors),
        Palette = KeepPalette && Palettes.Picture is { } picture ? Palettes.Sets[picture] : null,
        Preprocessing = Preprocessing,
        TileCount = TileCount,
    };

    // With fitPalette, the palette is picked from the picture even when one is kept.
    private TileDocument Convert(RgbImage image, Tileset? tileset = null, bool fitPalette = false) =>
        TileConverter.Convert(image, tileset ?? Tiles, fitPalette ? Options() with { Palette = null } : Options());

    // Another version of the same drawing (converted again, or with another grid) keeps the outline and the pixel layer: the pixels
    // stay where they are, and those outside the new grid are left out.
    private TileDocument InSameDrawing(TileDocument document)
    {
        document.Pixels = Document.Pixels.Resized(document.Columns, document.Rows, document.Tileset.Width, document.Tileset.Height);
        document.PixelsVisible = Document.PixelsVisible;
        document.Outline = Document.Outline;
        return document;
    }

    private void Replace(TileDocument document, FileState? files = null)
    {
        Checkpoint(files: files);
        Document = document;
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    private bool Swap(List<Snapshot> from, List<Snapshot> to)
    {
        if (from.Count == 0)
        {
            return false;
        }

        var snapshot = from[^1];
        to.Add(new Snapshot(Document, Library, _origins, Palettes, _colorOrigins, Files(), snapshot.MarkDirty, _freshConversion));
        SetFiles(InThisDrawing(snapshot));
        Document = snapshot.Document;

        // The set shown stays shown when both libraries hold it; when the step added or deleted a set, the selection of the
        // snapshot comes back (so undoing a delete shows the set deleted).
        Library = snapshot.Library.Ids.Contains(Library.CurrentId) && Library.Ids.Contains(snapshot.Library.CurrentId)
            ? snapshot.Library.Select(IndexOf(snapshot.Library.Ids, Library.CurrentId))
            : snapshot.Library;
        Palettes = snapshot.Palettes.Ids.Contains(Palettes.CurrentId) && Palettes.Ids.Contains(snapshot.Palettes.CurrentId)
            ? snapshot.Palettes.Select(IndexOf(snapshot.Palettes.Ids, Palettes.CurrentId))
            : snapshot.Palettes;
        _origins = snapshot.Origins;
        _colorOrigins = snapshot.ColorOrigins;
        from.RemoveAt(from.Count - 1);
        if (snapshot.MarkDirty)
        {
            IsDirty = true;
        }

        // Back at a picture just converted there is again nothing to lose.
        _freshConversion = snapshot.IsFresh;
        ClampBrush();
        AppearanceChanged?.Invoke();
        return true;
    }

    private static int IndexOf(IReadOnlyList<Guid> ids, Guid id)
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

    private FileState Files() => new(
        _drawingId, ProjectPath, SourceImage, Columns, Rows, PaletteSize, KeepPalette, SampledPalette, TileCount, ShadeOffset, Preprocessing, _frame, Title, _sourceSize);

    private void SetFiles(FileState files) =>
        (_drawingId, ProjectPath, SourceImage, Columns, Rows, PaletteSize, KeepPalette, SampledPalette, TileCount, ShadeOffset, Preprocessing, _frame, Title, _sourceSize) = files;

    // The settings that undo or redo gives back. Within the same drawing, those that are no undo steps stay as they are, the file
    // name first of all: after saving under another name, undo must not make the next save write the earlier file.
    private FileState InThisDrawing(Snapshot snapshot)
    {
        var files = snapshot.Files;
        if (files.DrawingId != _drawingId)
        {
            return files;
        }

        return files with
        {
            ProjectPath = ProjectPath,
            TileCount = TileCount,
            ShadeOffset = HasShades(snapshot.ColorOrigins) || HasShades(_colorOrigins) ? files.ShadeOffset : ShadeOffset,
            Preprocessing = Preprocessing,
            Frame = _frame,
            Title = Title,
        };
    }

    private static bool HasShades(ColorOrigin?[] origins) => Array.Exists(origins, origin => origin is { IsShade: true });

    // The document, the tilesets, the palettes and the owners of the document's tiles and colors as they were before a change.
    private sealed record Snapshot(
        TileDocument Document,
        TilesetLibrary Library,
        Guid?[] Origins,
        PaletteLibrary Palettes,
        ColorOrigin?[] ColorOrigins,
        FileState Files,
        bool MarkDirty,
        bool IsFresh);

    // The file and the settings that go with a document, so undo after opening another file gives the earlier file back (a save
    // then writes the file shown).
    private readonly record struct FileState(
        Guid DrawingId,
        string? ProjectPath,
        string? SourceImage,
        int Columns,
        int? Rows,
        int PaletteSize,
        bool KeepPalette,
        bool SampledPalette,
        int? TileCount,
        double ShadeOffset,
        Preprocessing Preprocessing,
        ExportFrame? Frame,
        string? Title,
        (int Width, int Height)? SourceSize);

    // A color of a palette: the palette's id and the index in it; or the shade of it that FillBlanks draws its tiles in.
    private readonly record struct ColorOrigin(Guid Palette, int Index, bool IsShade = false)
    {
        public uint ColorIn(Palette palette, double shadeOffset) => IsShade ? ColorMath.Shade(palette[Index], shadeOffset) : palette[Index];
    }
}
