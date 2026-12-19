using System.Globalization;

namespace TilesetMonk;

/// <summary>Settings for <see cref="SvgExporter"/> and <see cref="PngExporter"/>.</summary>
public sealed record ExportOptions
{
    /// <summary>The largest <see cref="PixelSize"/>.</summary>
    public const int MaxPixelSize = 64;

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
