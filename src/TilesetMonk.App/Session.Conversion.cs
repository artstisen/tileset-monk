using System.Collections.Immutable;

namespace TilesetMonk.App;

// From picture to tiles: the conversion, the samples it starts from, and the size of the grid.
public sealed partial class Session
{
    // The size of the source picture, when known (SourceSize), and the picture that it was last read from the file for.
    private (int Width, int Height)? _sourceSize;
    private string? _sizeAskedFor;

    // The source picture as last read, so the preview of the preprocessing does not read the file again for every change.
    private (string Path, RgbImage Picture)? _picture;
    private (RgbImage Picture, int Columns, int? Rows, int TileWidth, int TileHeight)? _sourceKey;
    private RgbImage? _sourceSamples;
    private (RgbImage Source, Preprocessing Settings)? _previewKey;
    private RgbImage? _previewSamples;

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

    /// <summary>True when there is a source picture and the file is still there.</summary>
    public bool CanConvert => SourceImage is not null && File.Exists(SourceImage);

    /// <summary>True when the file of the picture just converted was cut off.</summary>
    public bool IsPictureIncomplete => _picture is var (path, picture) && path == SourceImage && picture.IsIncomplete;

    /// <summary>Converts the source picture again (after a change of the tiles or the preprocessing), as one undo step.</summary>
    public void Reconvert() => ReconvertWith(() => { });

    /// <summary>
    /// Sets the grid, as one undo step: the source picture is converted again (rows null to follow the picture's proportions), or
    /// a drawing without one, or with one that is gone, is resized (<see cref="ResizeDocument"/>; rows null to keep them).
    /// </summary>
    public void ConvertToGrid(int columns, int? rows)
    {
        if (!CanConvert)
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

    /// <summary>
    /// The rows a grid of <paramref name="columns"/> gets: from the picture's proportions when the picture's size is known and the
    /// rows follow it, otherwise in proportion to the drawing now. A picture is converted with the tileset shown, whose tiles can
    /// have another size than those of the drawing.
    /// </summary>
    public int RowsForColumns(int columns)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        var converts = CanConvert;
        var tiles = converts ? Tiles : Document.Tileset;
        if (converts && Rows is null && SourceSize() is var (width, height))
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
        if (!CanConvert)
        {
            ScaleDocument(columns, rows);
            if (SourceImage is not null)
            {
                // For when the picture is back: converting then gives the size the drawing has.
                (Columns, Rows) = (columns, Rows is null ? null : rows);
            }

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

    // The size of the source picture, or null when it cannot be read. For a project just opened it is read when first needed, and not
    // when opening: a picture on a network drive that is gone can keep the app waiting.
    private (int Width, int Height)? SourceSize()
    {
        if (_sourceSize is null && SourceImage is not null && _sizeAskedFor != SourceImage)
        {
            _sizeAskedFor = SourceImage;
            try
            {
                _sourceSize = ImageFile.SizeOf(SourceImage);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                // Not known: the rows then follow the drawing.
            }
        }

        return _sourceSize;
    }

    private RgbImage? PictureIfReadable()
    {
        try
        {
            return SourceImage is null ? null : LoadPicture(SourceImage);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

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
}
