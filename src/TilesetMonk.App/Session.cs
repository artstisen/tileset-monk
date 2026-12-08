namespace TilesetMonk.App;

/// <summary>
/// The open work: the document, where it came from, the conversion settings, the brush and the undo history.
/// Everything here is independent of the screen, so it can be tested without a window.
/// </summary>
public sealed class Session
{
    /// <summary>The most colors a document can have in the app; the canvas palette's top entries are the interface's.</summary>
    public const int MaxColors = 240;

    private const int MaxUndo = 100;

    private readonly List<TileDocument> _undo = [];
    private readonly List<TileDocument> _redo = [];

    public Session()
    {
        Document = new TileDocument(BuiltInTiles.Create(), BuiltInTiles.DefaultPalette(), 80, 30);
        Brush = new Brush(1, 1, 0, BrushMode.All);
    }

    public TileDocument Document { get; private set; }

    public Brush Brush { get; set; }

    public string? ProjectPath { get; private set; }

    public string? SourceImage { get; private set; }

    public int Columns { get; set; } = 120;

    /// <summary>The conversion rows, or null to follow the picture's proportions.</summary>
    public int? Rows { get; set; }

    public int PaletteSize { get; set; } = 32;

    public bool IsDirty { get; private set; }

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
        var painted = Brush.Apply(cell);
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
    }

    /// <summary>Converts the source picture again (after a change of grid, colors or tiles).</summary>
    public void Reconvert()
    {
        if (SourceImage is null)
        {
            throw new InvalidOperationException("There is no picture to convert; use 'open <picture>' first.");
        }

        Replace(Convert(ImageFile.Load(SourceImage)));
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
        ProjectPath = full;
        SourceImage = project.SourceImage;
        if (project.Conversion is { } conversion)
        {
            Columns = conversion.Columns;
            Rows = conversion.Rows;
            PaletteSize = Math.Min(conversion.PaletteSize, MaxColors);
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

        var conversion = new ConversionOptions { Columns = Columns, Rows = Rows, PaletteSize = PaletteSize };
        ProjectFile.Save(new TileProject(Document, SourceImage, conversion), target);
        ProjectPath = target;
        IsDirty = false;
    }

    /// <summary>
    /// Loads a tileset from a <c>.tiles</c> file or a folder of tile pictures. With a source picture, the picture is converted again;
    /// without one, the cells keep their tile numbers.
    /// </summary>
    public void LoadTiles(string path, string pattern)
    {
        var tileset = Directory.Exists(path) ? TileImages.ReadFolder(path, pattern) : ProjectFile.LoadTileset(path);
        if (SourceImage is not null)
        {
            var image = ImageFile.Load(SourceImage);
            Replace(Convert(image, tileset));
            return;
        }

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
    public void SetOutline(TileOutline outline)
    {
        ArgumentNullException.ThrowIfNull(outline);
        if (outline == Document.Outline)
        {
            return;
        }

        Checkpoint();
        Document.Outline = outline;
        AppearanceChanged?.Invoke();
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
                var empty = document.Tileset[cell.Tile].Mask.SetCount == 0 || palette[cell.Foreground] == palette[cell.Background];
                if (empty && (only is null || palette[cell.Background] == only))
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

    public void SetColor(int index, uint color)
    {
        Checkpoint();
        Document.Palette = Document.Palette.With(index, color);
        AppearanceChanged?.Invoke();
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

    private TileDocument Convert(RgbImage image, Tileset? tileset = null) =>
        TileConverter.Convert(
            image,
            tileset ?? Document.Tileset,
            new ConversionOptions { Columns = Columns, Rows = Rows, PaletteSize = Math.Min(PaletteSize, MaxColors) });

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
