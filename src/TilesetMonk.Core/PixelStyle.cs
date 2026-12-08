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
