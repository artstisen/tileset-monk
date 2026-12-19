namespace TilesetMonk;

/// <summary>
/// A frame over the drawing that crops exports to an exact size: the picture's size in output pixels, the scale, and the tile pixel
/// at its top-left corner. Saved with the project; the drawing itself is never cropped.
/// </summary>
/// <param name="Width">The width of the picture, in output pixels.</param>
/// <param name="Height">The height of the picture, in output pixels.</param>
/// <param name="Scale">Output pixels for each tile pixel.</param>
/// <param name="X">The tile pixel at the left edge; negative before the drawing.</param>
/// <param name="Y">The tile pixel at the top edge.</param>
public sealed record ExportFrame(int Width, int Height, int Scale, int X, int Y)
{
    /// <summary>How the pixels are drawn.</summary>
    public PixelStyle Style { get; init; } = PixelStyle.Square;

    /// <summary>The color where the frame reaches past the drawing, or null to choose it from the drawing (<see cref="EdgeOf"/>).</summary>
    public uint? EdgeColor { get; init; }

    /// <summary>The width the frame covers, in tile pixels.</summary>
    public double TilePixelsWide => (double)Width / Scale;

    /// <summary>The height the frame covers, in tile pixels.</summary>
    public double TilePixelsHigh => (double)Height / Scale;

    /// <summary>True when every value is within the limits of <see cref="ExportOptions"/>.</summary>
    public bool IsValid =>
        Width is >= 1 and <= PngExporter.MaxDimension && Height is >= 1 and <= PngExporter.MaxDimension
        && Scale is >= 1 and <= ExportOptions.MaxPixelSize
        && X is >= -ExportOptions.MaxCorner and <= ExportOptions.MaxCorner && Y is >= -ExportOptions.MaxCorner and <= ExportOptions.MaxCorner
        && Enum.IsDefined(Style);

    /// <summary>The frame with another size and scale, around the same middle.</summary>
    /// <remarks>Halves are rounded to even: rounded to one side, the frame would walk when the scale goes up and down again.</remarks>
    public ExportFrame Resized(int width, int height, int scale) => this with
    {
        Width = width,
        Height = height,
        Scale = scale,
        X = (int)Math.Round(X + (TilePixelsWide / 2) - ((double)width / scale / 2)),
        Y = (int)Math.Round(Y + (TilePixelsHigh / 2) - ((double)height / scale / 2)),
    };

    /// <summary>The frame in the middle of <paramref name="document"/>.</summary>
    public ExportFrame CenteredOn(TileDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var pixels = document.Pixels;
        return this with { X = (int)Math.Floor((pixels.Width - TilePixelsWide) / 2), Y = (int)Math.Floor((pixels.Height - TilePixelsHigh) / 2) };
    }

    /// <summary>The color where the frame reaches past <paramref name="document"/>.</summary>
    public uint EdgeOf(TileDocument document) => ToOptions().EdgeOf(document);

    /// <summary>The settings that export this frame.</summary>
    /// <param name="metadata">Texts to write into the file, or null.</param>
    public ExportOptions ToOptions(ExportMetadata? metadata = null) => new()
    {
        Size = (Width, Height),
        Corner = (X, Y),
        PixelSize = Scale,
        Style = Style,
        EdgeColor = EdgeColor,
        Metadata = metadata,
    };
}
