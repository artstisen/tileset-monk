namespace AsciiCanvas;

/// <summary>
/// A line along the inside edge of the shape of every custom glyph (<see cref="CellCanvas.GlyphOutline"/>): where a set pixel
/// meets a clear pixel or the edge of the cell. Set pixels that touch have no line between them, and holes are outlined too.
/// Cells whose foreground and background are the same are outlined too, so the outline shows the shape there.
/// </summary>
public readonly record struct GlyphOutline
{
    /// <summary>The thickest outline, as a part of a glyph pixel.</summary>
    public const double MaxWidth = 0.5;

    /// <summary>Creates an outline.</summary>
    /// <param name="color">The color of the line.</param>
    /// <param name="width">The thickness as a part of a glyph pixel, more than 0 and at most <see cref="MaxWidth"/>; at least one device pixel is drawn.</param>
    public GlyphOutline(CellColor color, double width)
    {
        if (double.IsNaN(width) || width <= 0 || width > MaxWidth)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "The width must be more than 0 and at most 0.5.");
        }

        Color = color;
        Width = width;
    }

    /// <summary>The color of the line.</summary>
    public CellColor Color { get; }

    /// <summary>The thickness as a part of a glyph pixel.</summary>
    public double Width { get; }
}
