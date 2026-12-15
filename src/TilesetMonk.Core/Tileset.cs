namespace TilesetMonk;

/// <summary>
/// The tiles a picture is built from. All tiles have the same size (3 x 5 for the built-in tiles). Immutable: the editing methods return a new tileset.
/// </summary>
public sealed class Tileset
{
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

    /// <summary>Returns a tileset without the tile at <paramref name="index"/>; the tiles after it move one place up.</summary>
    /// <param name="index">The index of the tile to remove.</param>
    /// <returns>The new tileset.</returns>
    /// <exception cref="InvalidOperationException">The tileset has only one tile.</exception>
    public Tileset Remove(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
        if (Count == 1)
        {
            throw new InvalidOperationException("A tileset needs at least one tile.");
        }

        return new Tileset([.. _tiles[..index], .. _tiles[(index + 1)..]]);
    }

    /// <summary>Returns a tileset with the tile at <paramref name="from"/> moved to <paramref name="to"/>; the tiles between shift.</summary>
    /// <param name="from">The index of the tile to move.</param>
    /// <param name="to">The index it gets.</param>
    /// <returns>The new tileset.</returns>
    public Tileset Move(int from, int to)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(from);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(from, Count);
        ArgumentOutOfRangeException.ThrowIfNegative(to);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(to, Count);
        var tiles = _tiles.ToList();
        var tile = tiles[from];
        tiles.RemoveAt(from);
        tiles.Insert(to, tile);
        return new Tileset(tiles);
    }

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
