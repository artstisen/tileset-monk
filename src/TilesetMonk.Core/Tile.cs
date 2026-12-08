namespace TilesetMonk;

/// <summary>One tile of a <see cref="Tileset"/>: a name for people and the mask that is drawn.</summary>
/// <param name="Name">A display name, such as the file the tile came from.</param>
/// <param name="Mask">The pixels of the tile.</param>
public sealed record Tile(string Name, TileMask Mask);
