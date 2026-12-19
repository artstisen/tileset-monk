namespace TilesetMonk.App;

// The palettes to paint with, and which of their colors painted each color of the document.
public sealed partial class Session
{
    /// <summary>The document color that color <paramref name="index"/> of the selected palette painted, or null when none has yet.</summary>
    private int? DocumentColorOf(int index)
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

        return Colors.IndexOf(Document.Palette[documentColor]) is >= 0 and var same ? same : null;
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
    /// Sets every color of the selected palette to those of <paramref name="from"/> changed by the given amounts, in OKLCH (see
    /// <see cref="ColorMath.Adjust"/>), with the cells painted from it. The outline color is not part of it. A row of clicks on the panel's buttons passes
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

    // A color of a palette: the palette's id and the index in it; or the shade of it that FillBlanks draws its tiles in.
    private readonly record struct ColorOrigin(Guid Palette, int Index, bool IsShade = false)
    {
        public uint ColorIn(Palette palette, double shadeOffset) => IsShade ? ColorMath.Shade(palette[Index], shadeOffset) : palette[Index];
    }
}
