namespace TilesetMonk;

/// <summary>Neighbouring pixels of one color in a row of a <see cref="PixelLayer"/>.</summary>
/// <param name="X">The first pixel's column.</param>
/// <param name="Y">The row.</param>
/// <param name="Length">The number of pixels, at least 1.</param>
/// <param name="Color">The color as 0xRRGGBB.</param>
public readonly record struct PixelRun(int X, int Y, int Length, uint Color);
