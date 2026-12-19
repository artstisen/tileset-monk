using System.Globalization;

namespace TilesetMonk;

/// <summary>Settings for <see cref="SvgExporter"/> and <see cref="PngExporter"/>.</summary>
public sealed record ExportOptions
{
    /// <summary>The largest <see cref="PixelSize"/>.</summary>
    public const int MaxPixelSize = 64;

    /// <summary>The farthest <see cref="Corner"/> from the drawing's, in tile pixels.</summary>
    public const int MaxCorner = 1_000_000;

    /// <summary>
    /// Output pixels per tile pixel, 1 to <see cref="MaxPixelSize"/>: a 3 x 5 tile at 8 is 24 x 40 pixels in a PNG.
    /// In an SVG it sets the default display size; the drawing itself scales freely.
    /// </summary>
    public int PixelSize { get; init; } = 8;

    /// <summary>
    /// An exact size for the picture, in output pixels, or null for the size of the drawing. The drawing is centered at the largest
    /// whole pixel size that fits (<see cref="PixelSize"/> is not used), and <see cref="EdgeColor"/> fills the rest.
    /// </summary>
    public (int Width, int Height)? Size { get; init; }

    /// <summary>
    /// With <see cref="Size"/>: the tile pixel at the top-left corner of the picture, so the picture is a frame that crops the
    /// drawing at <see cref="PixelSize"/>. It can lie outside the drawing, also before it (negative): <see cref="EdgeColor"/> fills
    /// what the drawing does not. Null to fit the whole drawing in.
    /// </summary>
    public (int X, int Y)? Corner { get; init; }

    /// <summary>Texts to write into the file, or null for none.</summary>
    public ExportMetadata? Metadata { get; init; }

    /// <summary>
    /// The color around the drawing with <see cref="Size"/>, as 0xRRGGBB. Null for the background color most cells have, or the
    /// grout color in the stone styles.
    /// </summary>
    public uint? EdgeColor { get; init; }

    /// <summary>How each tile pixel is drawn.</summary>
    public PixelStyle Style { get; init; } = PixelStyle.Square;

    /// <summary>For <see cref="PixelStyle.Gap"/> and <see cref="PixelStyle.Rounded"/>: the grout between pixels, as a part of a pixel (0 to 0.5).</summary>
    public double Gap { get; init; } = 0.15;

    /// <summary>For <see cref="PixelStyle.Rounded"/>: the corner radius, as a part of a stone's size (0 to 0.5; 0.5 makes circles).</summary>
    public double CornerRadius { get; init; } = 0.3;

    /// <summary>For <see cref="PixelStyle.Gap"/> and <see cref="PixelStyle.Rounded"/>: the grout color, as 0xRRGGBB.</summary>
    public uint GroutColor { get; init; } = 0x101010;

    /// <summary>The color around the drawing: <see cref="EdgeColor"/>, or the one it stands for when it is null.</summary>
    internal uint EdgeOf(TileDocument document)
    {
        if (EdgeColor is { } color)
        {
            return color;
        }

        if (Style != PixelStyle.Square)
        {
            return GroutColor;
        }

        // The background color most cells have.
        var counts = new int[document.Palette.Count];
        foreach (var cell in document.Cells)
        {
            counts[cell.Background]++;
        }

        return document.Palette[Array.IndexOf(counts, counts.Max())];
    }

    internal void Validate()
    {
        if (PixelSize is < 1 or > MaxPixelSize)
        {
            throw new ArgumentException($"PixelSize must be 1 to {MaxPixelSize}; got {PixelSize}.", nameof(PixelSize));
        }

        if (Size is { Width: < 1 } or { Height: < 1 } or { Width: > PngExporter.MaxDimension } or { Height: > PngExporter.MaxDimension })
        {
            throw new ArgumentException($"Size must be 1 to {PngExporter.MaxDimension} each way; got {Size}.", nameof(Size));
        }

        if (Corner is var (x, y) && (Size is null || Math.Abs((long)x) > MaxCorner || Math.Abs((long)y) > MaxCorner))
        {
            throw new ArgumentException($"Corner needs Size, and at most {MaxCorner} each way; got {Corner}.", nameof(Corner));
        }

        Metadata?.Validate();
        if (Gap is < 0 or > 0.5 || double.IsNaN(Gap))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"Gap must be 0 to 0.5; got {Gap}."), nameof(Gap));
        }

        if (CornerRadius is < 0 or > 0.5 || double.IsNaN(CornerRadius))
        {
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"CornerRadius must be 0 to 0.5; got {CornerRadius}."), nameof(CornerRadius));
        }
    }
}
