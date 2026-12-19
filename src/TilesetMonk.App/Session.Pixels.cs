namespace TilesetMonk.App;

// Drawing on the pixel layer over the tiles (TileDocument.Pixels): the Pixel tab.
public sealed partial class Session
{
    /// <summary>The largest drawing, in tile pixels, that <see cref="FillPixels"/> takes (16 million).</summary>
    public const int MaxFillPixels = 16 * 1024 * 1024;

    /// <summary>
    /// A color picked or typed that the palette shown does not have, or null: the pixel color is then the brush's foreground.
    /// Choosing another foreground clears it.
    /// </summary>
    public uint? OtherPixelColor { get; private set; }

    /// <summary>The color the pencil and the fill draw in.</summary>
    public uint PixelColor => OtherPixelColor ?? Colors[Brush.Foreground];

    /// <summary>
    /// True when the drawing has unsaved changes and pixels: Clear would lose them. Converting keeps the pixels, so drawing them is
    /// not one of <see cref="HasUnsavedEdits"/>.
    /// </summary>
    public bool HasUnsavedPixels => IsDirty && !Document.Pixels.IsEmpty;

    /// <summary>Makes <paramref name="color"/> the pixel color: the brush's foreground when the palette shown has it.</summary>
    public void SetPixelColor(uint color)
    {
        color &= 0xFFFFFF;
        var index = Colors.Colors.ToList().IndexOf(color);
        if (index >= 0)
        {
            Brush = Brush with { Foreground = (byte)index };
        }

        OtherPixelColor = index >= 0 ? null : color;
    }

    /// <summary>The pixel color is the brush's foreground again.</summary>
    public void UsePaletteForPixels() => OtherPixelColor = null;

    /// <summary>
    /// The color shown at a tile pixel: the pixel layer's when it is shown, else the tile's (without the outline). Null outside the
    /// drawing.
    /// </summary>
    public uint? ColorAt(int x, int y)
    {
        var document = Document;
        var tiles = document.Tileset;
        if (x < 0 || y < 0 || x >= document.Pixels.Width || y >= document.Pixels.Height)
        {
            return null;
        }

        if (document.PixelsVisible && document.Pixels[x, y] is { } pixel)
        {
            return pixel;
        }

        var cell = document[x / tiles.Width, y / tiles.Height];
        return document.Palette[tiles[cell.Tile].Mask[x % tiles.Width, y % tiles.Height] ? cell.Foreground : cell.Background];
    }

    /// <summary>Takes the color shown at a tile pixel as the pixel color.</summary>
    /// <returns>The color, or null outside the drawing.</returns>
    public uint? PickPixel(int x, int y)
    {
        if (ColorAt(x, y) is not { } color)
        {
            return null;
        }

        SetPixelColor(color);
        return color;
    }

    /// <summary>
    /// Gives pixels of the layer a color, or makes them transparent (null). Pixels outside the drawing are left out. A hidden layer
    /// is shown, so what is drawn can be seen.
    /// </summary>
    /// <param name="pixels">Where.</param>
    /// <param name="color">The color as 0xRRGGBB, or null for transparent.</param>
    /// <param name="checkpoint">True to remember the drawing for undo first, if anything changes; false for the rest of a stroke.</param>
    /// <returns>False when the layer already looked like that.</returns>
    public bool DrawPixels(IEnumerable<(int X, int Y)> pixels, uint? color, bool checkpoint)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        return DrawPixels(pixels.Select(at => (at.X, at.Y, color)), checkpoint);
    }

    /// <summary>As <see cref="DrawPixels(IEnumerable{ValueTuple{int, int}}, uint?, bool)"/>, with a color for each pixel: a stamp.</summary>
    public bool DrawPixels(IEnumerable<(int X, int Y, uint? Color)> pixels, bool checkpoint)
    {
        var layer = Document.Pixels.With(pixels);
        if (ReferenceEquals(layer, Document.Pixels))
        {
            return false;
        }

        ChangePixels(layer, visible: true, checkpoint);
        return true;
    }

    /// <summary>
    /// Gives the area around a tile pixel the pixel color, as one undo step: the transparent pixels up to those drawn, or the drawn
    /// pixels of one color, connected by their sides. The tiles under the layer do not count, so their texture does not stop it.
    /// </summary>
    /// <returns>The number of pixels filled.</returns>
    /// <exception cref="InvalidOperationException">The drawing is larger than <see cref="MaxFillPixels"/>.</exception>
    public int FillPixels(int x, int y)
    {
        var color = PixelColor;
        var layer = Document.Pixels;
        var (width, height) = (layer.Width, layer.Height);
        if (x < 0 || y < 0 || x >= width || y >= height || layer[x, y] == color)
        {
            return 0;
        }

        if ((long)width * height > MaxFillPixels)
        {
            throw new InvalidOperationException("This drawing is too large to fill an area.");
        }

        var old = layer[x, y];

        // A run of a row at a time: each run finds the starts of the runs above and below it.
        var seen = new bool[width * height];
        var area = new List<(int X, int Y)>();
        var starts = new Stack<(int X, int Y)>();
        starts.Push((x, y));
        while (starts.TryPop(out var start))
        {
            if (!Takes(start.X, start.Y))
            {
                continue;
            }

            var left = start.X;
            while (left > 0 && Takes(left - 1, start.Y))
            {
                left--;
            }

            for (var at = left; at < width && Takes(at, start.Y); at++)
            {
                seen[(start.Y * width) + at] = true;
                area.Add((at, start.Y));
                foreach (var next in (ReadOnlySpan<int>)[start.Y - 1, start.Y + 1])
                {
                    if (next >= 0 && next < height && Takes(at, next) && (at == left || !Takes(at - 1, next)))
                    {
                        starts.Push((at, next));
                    }
                }
            }
        }

        DrawPixels(area, color, checkpoint: true);
        return area.Count;

        bool Takes(int atX, int atY) => !seen[(atY * width) + atX] && layer[atX, atY] == old;
    }

    /// <summary>Shows or hides the pixel layer, on screen and in exports, as one undo step.</summary>
    public void ShowPixels(bool visible)
    {
        if (visible != Document.PixelsVisible)
        {
            ChangePixels(Document.Pixels, visible, checkpoint: true);
        }
    }

    /// <summary>Makes every pixel transparent, as one undo step.</summary>
    /// <returns>False when there was none.</returns>
    public bool ClearPixels()
    {
        if (Document.Pixels.IsEmpty)
        {
            return false;
        }

        var tiles = Document.Tileset;
        ChangePixels(new PixelLayer(Document.Columns, Document.Rows, tiles.Width, tiles.Height), Document.PixelsVisible, checkpoint: true);
        return true;
    }

    /// <summary>True when <see cref="Resample"/> to this many columns would cut off pixels that are not saved.</summary>
    public bool ResampleCutsPixels(int columns) => CutsPixels(columns, RowsForColumns(columns));

    /// <summary>True when <see cref="Reconvert"/> would cut off pixels that are not saved: the tileset shown has smaller tiles.</summary>
    public bool ReconvertCutsPixels() => CutsPixels(Columns, Rows ?? RowsForColumns(Columns));

    private bool CutsPixels(int columns, int rows)
    {
        if (!HasUnsavedPixels)
        {
            return false;
        }

        var tiles = SourceImage is null ? Document.Tileset : Tiles;
        var (width, height) = (columns * tiles.Width, rows * tiles.Height);
        return (width < Document.Pixels.Width || height < Document.Pixels.Height)
            && Document.Pixels.Runs().Any(run => run.X + run.Length > width || run.Y >= height);
    }

    private void ChangePixels(PixelLayer layer, bool visible, bool checkpoint)
    {
        MarkChangedKeptByConverting(checkpoint);
        Document.Pixels = layer;
        Document.PixelsVisible = visible;
    }
}
