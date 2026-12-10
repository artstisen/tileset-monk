namespace TilesetMonk.App;

/// <summary>
/// The open work: the document, where it came from, the conversion settings, the brush and the undo history.
/// Everything here is independent of the screen, so it can be tested without a window. It starts with the built-in tiles and
/// palette.
/// </summary>
/// <param name="random">Picks the tiles of <see cref="RandomTiles"/>; tests pass one with a fixed seed. Null for a shared one.</param>
public sealed class Session(Random? random = null)
{
    /// <summary>The most colors a document can have in the app; the canvas palette's top entries are the interface's.</summary>
    public const int MaxColors = 240;

    private const int MaxUndo = 100;

    private readonly List<TileDocument> _undo = [];
    private readonly List<TileDocument> _redo = [];
    private readonly Random _random = random ?? Random.Shared;

    // The size of the source picture, from the last conversion; unknown for a project until it is converted again.
    private (int Width, int Height)? _sourceSize;

    // True from a conversion until the next change; see HasUnsavedEdits.
    private bool _freshConversion;

    public TileDocument Document { get; private set; } = new(BuiltInTiles.Create(), BuiltInTiles.DefaultPalette(), 80, 30);

    public Brush Brush { get; set; } = new(1, 1, 0, BrushMode.All);

    public string? ProjectPath { get; private set; }

    public string? SourceImage { get; private set; }

    public int Columns { get; set; } = 120;

    /// <summary>The conversion rows, or null to follow the picture's proportions.</summary>
    public int? Rows { get; set; }

    public int PaletteSize { get; set; } = 32;

    /// <summary>
    /// True when the palette was chosen by hand (taken from another picture, or colors changed): converting, also a new picture,
    /// then uses the document's palette instead of picking one. <c>colors &lt;n&gt;</c> sets it back to false.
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

    /// <summary>Raised when the tileset or palette object changes, so the screen can update glyphs and colors.</summary>
    public event Action? AppearanceChanged;

    /// <summary>Remembers the document before a change, for <see cref="Undo"/>. Call it once per user action (a whole paint stroke).</summary>
    public void Checkpoint()
    {
        _undo.Add(Document.Clone());
        if (_undo.Count > MaxUndo)
        {
            _undo.RemoveAt(0);
        }

        _redo.Clear();
        IsDirty = true;
    }

    public bool Undo() => Swap(_undo, _redo);

    public bool Redo() => Swap(_redo, _undo);

    /// <summary>
    /// Paints one cell with the brush. Returns false if the cell is outside the document or already looks like that.
    /// With <paramref name="checkpoint"/>, the document is remembered for undo first, but only if the cell really changes.
    /// </summary>
    public bool Paint(int column, int row, bool checkpoint)
    {
        if (column < 0 || row < 0 || column >= Document.Columns || row >= Document.Rows)
        {
            return false;
        }

        var cell = Document[column, row];
        var painted = BrushForCell().Apply(cell);
        if (painted == cell)
        {
            return false;
        }

        if (checkpoint)
        {
            Checkpoint();
        }

        Document[column, row] = painted;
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

        var tileset = Document.Tileset;
        var shapes = Enumerable.Range(0, tileset.Count).Where(i => tileset[i].Mask.SetCount > 0).ToArray();
        return shapes.Length == 0 ? Brush : Brush with { Tile = shapes[_random.Next(shapes.Length)] };
    }

    /// <summary>Takes tile and colors from a cell into the brush.</summary>
    public void Pick(int column, int row)
    {
        if (column >= 0 && row >= 0 && column < Document.Columns && row < Document.Rows)
        {
            var cell = Document[column, row];
            Brush = Brush with { Tile = cell.Tile, Foreground = cell.Foreground, Background = cell.Background };
        }
    }

    /// <summary>Opens a picture and converts it with the current settings and tileset.</summary>
    public void OpenPicture(string path)
    {
        var full = Path.GetFullPath(path);
        var image = ImageFile.Load(full);
        Replace(Convert(image));
        SourceImage = full;
        ProjectPath = null;
        _freshConversion = true;
    }

    /// <summary>Converts the source picture again (after a change of grid, colors or tiles).</summary>
    public void Reconvert()
    {
        if (SourceImage is null)
        {
            throw new InvalidOperationException("There is no picture to convert; use 'open <picture>' first.");
        }

        Replace(Convert(ImageFile.Load(SourceImage)));
        _freshConversion = true;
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

        var conversion = new ConversionOptions { Columns = Columns, Rows = Rows, PaletteSize = PaletteSize, KeepPalette = KeepPalette, SampledPalette = SampledPalette };
        ProjectFile.Save(new TileProject(Document, SourceImage, conversion), target);
        ProjectPath = target;
        IsDirty = false;
    }

    /// <summary>
    /// Loads a tileset from a <c>.tiles</c> file or a folder of tile pictures. With a source picture, the picture is converted again;
    /// without one, the cells keep their tile numbers.
    /// </summary>
    public void LoadTiles(string path, string pattern) =>
        UseTileset(Directory.Exists(path) ? TileImages.ReadFolder(path, pattern) : ProjectFile.LoadTileset(path));

    /// <summary>Goes back to the built-in tiles (see <see cref="UseTileset"/>).</summary>
    public void ResetTiles() => UseTileset(BuiltInTiles.Create());

    /// <summary>
    /// Starts with a tileset (the one saved from the last run), before anything is done: no undo step, and the document is not
    /// changed for saving.
    /// </summary>
    public void StartWith(Tileset tileset)
    {
        ArgumentNullException.ThrowIfNull(tileset);
        Document = new TileDocument(tileset, Document.Palette, Document.Columns, Document.Rows);
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>
    /// Uses another tileset. With a source picture, the picture is converted again; without one, the cells keep their tile
    /// numbers (which the new tileset must have).
    /// </summary>
    public void UseTileset(Tileset tileset)
    {
        ArgumentNullException.ThrowIfNull(tileset);
        if (SourceImage is not null)
        {
            var image = ImageFile.Load(SourceImage);
            Replace(Convert(image, tileset));
            return;
        }

        // Checked on a copy first, so a tileset with too few tiles leaves no empty undo step.
        _ = new TileDocument(tileset, Document.Palette, Document.Columns, Document.Rows, Document.Cells);
        Checkpoint();
        Document.Tileset = tileset;
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>Replaces a tile. A tile-editor stroke remembers the document once (<paramref name="checkpoint"/> on its first change).</summary>
    public void SetTile(int index, Tile tile, bool checkpoint = true)
    {
        if (checkpoint)
        {
            Checkpoint();
        }

        Document.Tileset = Document.Tileset.Replace(index, tile);
        AppearanceChanged?.Invoke();
    }

    /// <summary>Adds an empty tile and returns its index.</summary>
    public int AddTile(string name)
    {
        var tileset = Document.Tileset;
        if (tileset.Count >= Tileset.MaxTiles)
        {
            throw new InvalidOperationException($"A tileset holds at most {Tileset.MaxTiles} tiles.");
        }

        Checkpoint();
        Document.Tileset = tileset.Add(new Tile(name, new TileMask(tileset.Width, tileset.Height, new bool[tileset.Width * tileset.Height])));
        AppearanceChanged?.Invoke();
        return Document.Tileset.Count - 1;
    }

    /// <summary>Changes the outline of the tiles (one undo step).</summary>
    public void SetOutline(TileOutline outline, bool checkpoint = true)
    {
        ArgumentNullException.ThrowIfNull(outline);
        if (outline == Document.Outline)
        {
            return;
        }

        if (checkpoint)
        {
            Checkpoint();
        }

        IsDirty = true;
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

        var index = palette.Colors.ToList().IndexOf(color & 0xFFFFFF);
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
    /// Takes the palette from another picture (the colors that represent it best, as many as <see cref="PaletteSize"/>) or project
    /// (its palette as it is), and keeps it. Only the colors change: every cell keeps its tile, and its two colors become the
    /// nearest colors of the new palette, so tiles placed or edited by hand stay as they are. One undo step.
    /// </summary>
    /// <param name="path">A picture or a <c>.tmonk</c> project.</param>
    /// <returns>The number of colors taken.</returns>
    public int UsePaletteFrom(string path)
    {
        var full = Path.GetFullPath(path);
        var palette = Path.GetExtension(full).Equals(".tmonk", StringComparison.OrdinalIgnoreCase)
            ? ProjectFile.Load(full).Document.Palette
            : PaletteFitter.Fit(ImageFile.Load(full).Pixels, Math.Min(PaletteSize, MaxColors));
        if (palette.Count > MaxColors)
        {
            throw new InvalidDataException($"That palette has {palette.Count} colors; the app shows at most {MaxColors}.");
        }

        // Two colors can map to the same new one; a tile with a shape then gets a different foreground, so the shape stays visible.
        var nearest = Document.Palette.Colors.Select(palette.Nearest).ToArray();
        var tiles = Document.Tileset;
        var cells = Document.Cells.ToArray().Select(c =>
            (c with { Foreground = nearest[c.Foreground], Background = nearest[c.Background] }).WithVisibleShape(tiles[c.Tile].Mask, palette));
        Replace(new TileDocument(Document.Tileset, palette, Document.Columns, Document.Rows, [.. cells]) { Outline = Document.Outline });

        KeepPalette = true;
        SampledPalette = true;
        return palette.Count;
    }

    /// <summary>
    /// Changes every color of the palette at once, in OKLCH (see <see cref="ColorMath.Adjust"/>), as one undo step, and keeps the
    /// palette. The interface colors and the outline color are not part of it.
    /// </summary>
    /// <param name="lightness">The change of lightness in percent points (10 is a clear step).</param>
    /// <param name="saturation">The change of saturation in percent (-20 is a fifth less, -100 gray).</param>
    /// <param name="hue">The turn of the hue in degrees.</param>
    public void AdjustPalette(double lightness, double saturation, double hue) =>
        AdjustPaletteFrom(Document.Palette, lightness, saturation, hue, checkpoint: true);

    /// <summary>
    /// Sets the palette to <paramref name="from"/> changed by the given amounts. A row of clicks on the sidebar's buttons passes
    /// the palette from before the first click and the total so far, so the colors are computed once from it (no rounding builds
    /// up, and going back to 0 gives the colors back exactly), and only the first click is an undo step.
    /// </summary>
    public void AdjustPaletteFrom(Palette from, double lightness, double saturation, double hue, bool checkpoint)
    {
        ArgumentNullException.ThrowIfNull(from);
        if (checkpoint)
        {
            Checkpoint();
        }

        Document.Palette = from.Map(c => ColorMath.Adjust(c, lightness / 100, saturation, hue));
        KeepPalette = true;
        IsDirty = true;
        AppearanceChanged?.Invoke();
    }

    /// <summary>Sets the palette to <paramref name="palette"/> as it is (the palette buttons' reset to the original).</summary>
    public void UsePalette(Palette palette, bool checkpoint)
    {
        ArgumentNullException.ThrowIfNull(palette);
        if (checkpoint)
        {
            Checkpoint();
        }

        Document.Palette = palette;
        IsDirty = true;
        AppearanceChanged?.Invoke();
    }

    public void SetColor(int index, uint color)
    {
        Checkpoint();
        KeepPalette = true;
        Document.Palette = Document.Palette.With(index, color);
        AppearanceChanged?.Invoke();
    }

    /// <summary>
    /// The rows a grid of <paramref name="columns"/> gets: from the picture's proportions when the picture's size is known and the
    /// rows follow it, otherwise in proportion to the document's grid now.
    /// </summary>
    public int RowsForColumns(int columns)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        if (SourceImage is not null && Rows is null && _sourceSize is var (width, height))
        {
            return TileConverter.RowsFor(width, height, columns, Document.Tileset);
        }

        var rows = (int)Math.Round((double)Document.Rows * columns / Document.Columns, MidpointRounding.AwayFromZero);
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

        var explicitRows = Rows is not null;
        Columns = columns;
        Rows = explicitRows ? rows : null;
        Reconvert();
    }

    /// <summary>
    /// Gives a drawing a new grid size by scaling the cells: each new cell takes the old cell at the same place, so cells repeat
    /// when the grid grows and some are left out when it shrinks. One undo step.
    /// </summary>
    public void ScaleDocument(int columns, int rows)
    {
        var old = Document;
        var scaled = new TileDocument(old.Tileset, old.Palette, columns, rows) { Outline = old.Outline };
        for (var y = 0; y < rows; y++)
        {
            for (var x = 0; x < columns; x++)
            {
                scaled[x, y] = old[x * old.Columns / columns, y * old.Rows / rows];
            }
        }

        Replace(scaled);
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

        Replace(resized);
    }

    public void ClampBrush()
    {
        var maxColor = (byte)(Document.Palette.Count - 1);
        Brush = Brush with
        {
            Tile = Math.Min(Brush.Tile, Document.Tileset.Count - 1),
            Foreground = Math.Min(Brush.Foreground, maxColor),
            Background = Math.Min(Brush.Background, maxColor),
        };
    }

    private TileDocument Convert(RgbImage image, Tileset? tileset = null)
    {
        _sourceSize = (image.Width, image.Height);
        return TileConverter.Convert(
            image,
            tileset ?? Document.Tileset,
            new ConversionOptions
            {
                Columns = Columns,
                Rows = Rows,
                PaletteSize = Math.Min(PaletteSize, MaxColors),
                Palette = KeepPalette ? Document.Palette : null,
            });
    }

    private void Replace(TileDocument document)
    {
        Checkpoint();
        Document = document;
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    private bool Swap(List<TileDocument> from, List<TileDocument> to)
    {
        if (from.Count == 0)
        {
            return false;
        }

        to.Add(Document);
        Document = from[^1];
        from.RemoveAt(from.Count - 1);
        IsDirty = true;
        ClampBrush();
        AppearanceChanged?.Invoke();
        return true;
    }
}
