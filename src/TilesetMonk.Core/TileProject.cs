namespace TilesetMonk;

/// <summary>What a project file holds: the document, and where it came from so the conversion can be run again.</summary>
/// <param name="Document">The tiles, colors and cells.</param>
/// <param name="SourceImage">The full path of the picture the document was converted from, if any.</param>
/// <param name="Conversion">The settings of that conversion, if any. A fixed <see cref="ConversionOptions.Palette"/> is not saved.</param>
public sealed record TileProject(TileDocument Document, string? SourceImage = null, ConversionOptions? Conversion = null);
