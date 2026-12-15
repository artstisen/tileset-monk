namespace TilesetMonk;

/// <summary>
/// The tiles a picture is built from. All tiles have the same size (3 x 5 by default). Immutable: the editing methods return a new tileset.
/// </summary>
public sealed class Tileset
{
    /// <summary>The default tile width in pixels.</summary>
    public const int DefaultWidth = 3;

    /// <summary>The default tile height in pixels.</summary>
    public const int DefaultHeight = 5;

    /// <summary>The most tiles a tileset can hold.</summary>
    public const int MaxTiles = 256;

    private readonly Tile[] _tiles;

    /// <summary>Creates a tileset.</summary>
    /// <param name="tiles">1 to <see cref="MaxTiles"/> tiles, all of the same size.</param>
    public Tileset(IEnumerable<Tile> tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        _tiles = [.. tiles];
        if (_tiles.Length == 0)
        {
            throw new ArgumentException("A tileset needs at least one tile.", nameof(tiles));
        }

        if (_tiles.Length > MaxTiles)
        {
            throw new ArgumentException($"A tileset holds at most {MaxTiles} tiles; got {_tiles.Length}.", nameof(tiles));
        }

        Width = (_tiles[0] ?? throw new ArgumentNullException(nameof(tiles), "A tile is missing.")).Mask.Width;
        Height = _tiles[0].Mask.Height;
        foreach (var tile in _tiles)
        {
            ArgumentNullException.ThrowIfNull(tile, nameof(tiles));
            if (tile.Mask.Width != Width || tile.Mask.Height != Height)
            {
                throw new ArgumentException(
                    $"Tile '{tile.Name}' is {tile.Mask.Width}x{tile.Mask.Height}; the tileset is {Width}x{Height}.", nameof(tiles));
            }
        }
    }

    /// <summary>The tile width in pixels.</summary>
    public int Width { get; }

    /// <summary>The tile height in pixels.</summary>
    public int Height { get; }

    /// <summary>The tiles, in order; a cell refers to a tile by its index here.</summary>
    public IReadOnlyList<Tile> Tiles => _tiles;

    /// <summary>The number of tiles.</summary>
    public int Count => _tiles.Length;

    /// <summary>Gets a tile by index.</summary>
    /// <param name="index">The index, 0 to <see cref="Count"/> - 1.</param>
    public Tile this[int index] => _tiles[index];

    /// <summary>Returns a tileset with <paramref name="tile"/> added at the end.</summary>
    /// <param name="tile">The tile to add; it must have the tileset's size.</param>
    /// <returns>The new tileset.</returns>
    public Tileset Add(Tile tile) => new([.. _tiles, tile]);

    /// <summary>Returns a tileset with the tile at <paramref name="index"/> replaced (cells using it show the new tile).</summary>
    /// <param name="index">The index of the tile to replace.</param>
    /// <param name="tile">The new tile; it must have the tileset's size.</param>
    /// <returns>The new tileset.</returns>
    public Tileset Replace(int index, Tile tile)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        var tiles = (Tile[])_tiles.Clone();
        tiles[index] = tile;
        return new Tileset(tiles);
    }
}
