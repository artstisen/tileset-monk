namespace TilesetMonk;

/// <summary>How tile pixels are drawn when exporting.</summary>
public enum PixelStyle
{
    /// <summary>Plain squares that touch: the crisp pixel look.</summary>
    Square,

    /// <summary>Squares with grout between them, every pixel a separate stone (mosaic look).</summary>
    Gap,

    /// <summary>Like <see cref="Gap"/>, with rounded corners.</summary>
    Rounded,
}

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

        if (Gap is < 0 or > 0.5 || double.IsNaN(Gap))
        {
            throw new ArgumentException($"Gap must be 0 to 0.5; got {Gap}.", nameof(Gap));
        }

        if (CornerRadius is < 0 or > 0.5 || double.IsNaN(CornerRadius))
        {
            throw new ArgumentException($"CornerRadius must be 0 to 0.5; got {CornerRadius}.", nameof(CornerRadius));
        }
    }
}
