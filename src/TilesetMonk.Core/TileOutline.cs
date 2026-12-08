namespace TilesetMonk;

/// <summary>
/// A thin line in one color along the inside edge of each tile's shape (its set pixels), for the whole document. Where set pixels
/// touch, there is no line between them; holes in a shape are outlined too. Each tile is outlined separately, so shapes in
/// neighbouring cells get a line where they meet. A cell whose two colors are the same gets no outline, because the shape
/// cannot be seen. Immutable.
/// </summary>
public sealed record TileOutline
{
    /// <summary>The thickest outline, as a part of a tile pixel.</summary>
    public const double MaxWidth = 0.5;

    /// <summary>No outline drawn, with the default color and width ready for when it is switched on.</summary>
    public static TileOutline Hidden { get; } = new();

    /// <summary>True to draw the outline.</summary>
    public bool Visible { get; init; }

    /// <summary>The color of the line, as 0xRRGGBB.</summary>
    public uint Color
    {
        get;
        init => field = value & 0xFFFFFF;
    } = 0x101010;

    /// <summary>The thickness of the line as a part of a tile pixel, more than 0 and at most <see cref="MaxWidth"/> (0.15 is thin).</summary>
    public double Width
    {
        get;
        init
        {
            if (double.IsNaN(value) || value <= 0 || value > MaxWidth)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, $"The outline width must be more than 0 and at most {MaxWidth}.");
            }

            field = value;
        }
    } = 0.15;
}
