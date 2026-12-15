namespace TilesetMonk;

/// <summary>How <see cref="TileConverter"/> turns a picture into tiles. Saved with a project, so a conversion can be repeated.</summary>
public sealed record ConversionOptions
{
    /// <summary>The number of columns of tiles across the picture (1 to <see cref="TileDocument.MaxSize"/>).</summary>
    public required int Columns { get; init; }

    /// <summary>
    /// The number of rows, or null to keep the picture's proportions with square tile pixels (see <see cref="TileConverter.RowsFor"/>).
    /// A different value stretches the picture.
    /// </summary>
    public int? Rows { get; init; }

    /// <summary>How many colors to pick from the picture (1 to 256). Ignored when <see cref="Palette"/> is set.</summary>
    public int PaletteSize { get; init; } = 32;

    /// <summary>A palette to use as it is, instead of picking one from the picture; for matching several pictures to one palette.</summary>
    public Palette? Palette { get; init; }

    /// <summary>
    /// True when the document's palette was chosen by hand (taken from another picture, or colors changed): converting again should
    /// use the document's palette as <see cref="Palette"/> rather than pick a new one. Saved with a project.
    /// </summary>
    public bool KeepPalette { get; init; }

    /// <summary>True when the kept palette was sampled from another picture or project ("colors from"); saved with a project.</summary>
    public bool SampledPalette { get; init; }

    /// <summary>Tone and sharpening changes made to the samples before fitting (none by default); saved with a project.</summary>
    public Preprocessing Preprocessing { get; init; }

    /// <summary>
    /// How many tiles the conversion uses, from the first: null (or a number at least the tileset's size) for all of them. The
    /// document still gets the whole tileset. Saved with a project.
    /// </summary>
    public int? TileCount { get; init; }
}
