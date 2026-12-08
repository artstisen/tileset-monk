namespace TilesetMonk;

/// <summary>A rectangle in tile pixels (a tile pixel is 1 x 1), such as a strip of an outline.</summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public readonly record struct PixelRect(double X, double Y, double Width, double Height);
