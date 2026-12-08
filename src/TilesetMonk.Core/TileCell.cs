namespace TilesetMonk;

/// <summary>One cell of a <see cref="TileDocument"/>: which tile it shows, and in which palette colors.</summary>
/// <param name="Tile">The index of the tile in the document's <see cref="Tileset"/>.</param>
/// <param name="Foreground">The palette index for the tile's set pixels.</param>
/// <param name="Background">The palette index for the tile's clear pixels.</param>
public readonly record struct TileCell(int Tile, byte Foreground, byte Background);
