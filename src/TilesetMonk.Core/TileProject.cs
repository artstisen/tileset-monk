namespace TilesetMonk;

/// <summary>What a project file holds: the document, and where it came from so the conversion can be run again.</summary>
/// <param name="Document">The tiles, colors and cells.</param>
/// <param name="SourceImage">The full path of the picture the document was converted from, if any.</param>
/// <param name="Conversion">The settings of that conversion, if any. A fixed <see cref="ConversionOptions.Palette"/> is not saved.</param>
/// <param name="ShadeOffset">The offset (<see cref="ColorMath.Shade"/>) of the shades that empty cells were filled with.</param>
/// <param name="Frame">The frame that crops exports, or null when none was chosen.</param>
/// <param name="Title">The title written into exported files, or null.</param>
/// <param name="Shades">
/// Which palette colors are shades that empty cells were filled with, each with the palette color it is made from; null when the
/// file does not say.
/// </param>
public sealed record TileProject(
    TileDocument Document,
    string? SourceImage = null,
    ConversionOptions? Conversion = null,
    double ShadeOffset = ColorMath.DefaultShadeOffset,
    ExportFrame? Frame = null,
    string? Title = null,
    IReadOnlyDictionary<int, int>? Shades = null);
