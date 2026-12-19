namespace TilesetMonk.App;

// Empty cells: their color, and the faint tiles that fill them (FillBlanks).
public sealed partial class Session
{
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
        MarkChangedKeptByConverting(checkpoint: hasShades && checkpoint, isUndoStep: hasShades);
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

    // The shades of the document, each with the document color it is made from, as a project keeps them.
    private Dictionary<int, int> Shades()
    {
        var shades = new Dictionary<int, int>();
        for (var i = 0; i < Document.Palette.Count; i++)
        {
            if (ColorOriginOf(i) is { IsShade: true } shade && SourceOf(shade) is >= 0 and var source && ColorOriginOf(source) is not { IsShade: true })
            {
                shades[i] = source;
            }
        }

        return shades;
    }

    // The first document color equal to this one that is not a shade, or -1. Empty cells never get a shade: it would change with the
    // color it is made from and the offset, and filling them would make a shade of a shade.
    private int PlainColorOf(uint color) =>
        Enumerable.Range(0, Document.Palette.Count).FirstOrDefault(i => Document.Palette[i] == color && ColorOriginOf(i) is not { IsShade: true }, -1);

    // The document color a shade is made from, or -1 when the document does not have that color any more.
    private int SourceOf(ColorOrigin shade) =>
        shade.Palette == _documentColors ? shade.Index : Array.IndexOf(_colorOrigins, shade with { IsShade = false });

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
    private bool IsEmpty(TileCell cell) =>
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
        var matches = EmptyCells().FindAll(cell => only is null || palette[document[cell.Column, cell.Row].Background] == only);
        if (matches.Count == 0)
        {
            return 0;
        }

        color &= 0xFFFFFF;
        var index = PlainColorOf(color);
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
        [.. Tiles.Tiles.Take(UsedTiles).Where(tile => tile.Mask.HasShape)];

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

    // A color that a cell has as background is no shade, whatever the file says: it would change with the offset.
    private static Dictionary<int, int> ShadesOf(TileProject project)
    {
        if (project.Shades is not { } shades)
        {
            return GuessShades(project.Document, project.ShadeOffset);
        }

        var backgrounds = new HashSet<int>();
        foreach (var cell in project.Document.Cells)
        {
            backgrounds.Add(cell.Background);
        }

        return shades.Where(shade => !backgrounds.Contains(shade.Key)).ToDictionary();
    }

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

    private static bool HasShades(ColorOrigin?[] origins) => Array.Exists(origins, origin => origin is { IsShade: true });
}
