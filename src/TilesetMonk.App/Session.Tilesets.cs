namespace TilesetMonk.App;

// The tilesets to paint with, and which of them painted each tile of the document.
public sealed partial class Session
{
    /// <summary>
    /// The index of the document's copy of a tile (same name and pixels) that belongs to the tileset with id <paramref name="origin"/>,
    /// or that no tileset has claimed yet; -1 if there is none.
    /// </summary>
    private int DocumentTileOf(Tile tile, Guid origin)
    {
        var tiles = Document.Tileset;
        for (var i = 0; i < tiles.Count; i++)
        {
            if (tiles[i] == tile && (OriginOf(i) ?? origin) == origin)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The id of the tileset that a document tile belongs to, or null when no tileset has claimed it yet.</summary>
    private Guid? OriginOf(int documentTile) => documentTile < _origins.Length ? _origins[documentTile] : null;

    private void Claim(int documentTile, Guid origin)
    {
        if (OriginOf(documentTile) == origin)
        {
            return;
        }

        var origins = new Guid?[Math.Max(_origins.Length, documentTile + 1)];
        _origins.CopyTo(origins, 0);
        origins[documentTile] = origin;
        _origins = origins;
    }

    // Every tile of a document just converted with the tileset of that id belongs to it.
    private void ClaimAll(Guid origin) => _origins = [.. Enumerable.Repeat<Guid?>(origin, Document.Tileset.Count)];

    private static int IndexIn(Tileset tiles, Tile tile)
    {
        for (var i = 0; i < tiles.Count; i++)
        {
            if (tiles[i] == tile)
            {
                return i;
            }
        }

        return -1;
    }

    // A tile can join the document when it has the size of the document's tiles and there is room.
    private void CheckCanAdd(Tile tile)
    {
        var tiles = Document.Tileset;
        if (tile.Mask.Width != tiles.Width || tile.Mask.Height != tiles.Height)
        {
            throw new InvalidOperationException(
                $"This tileset has {tile.Mask.Width} x {tile.Mask.Height} tiles and the drawing {tiles.Width} x {tiles.Height}; a drawing takes tiles of one size.");
        }

        if (tiles.Count >= Tileset.MaxTiles)
        {
            throw new InvalidOperationException($"The drawing uses {Tileset.MaxTiles} different tiles, the most it can hold.");
        }
    }

    /// <summary>
    /// Loads a tileset from a <c>.tiles</c> file or a folder of tile pictures. With a source picture, the picture is converted again;
    /// without one, the document is not changed.
    /// </summary>
    /// <returns>False when there is no picture, or it cannot be read: the tileset is added and the document not changed.</returns>
    public bool LoadTiles(string path, string pattern) => UseTileset(ReadTiles(path, pattern));

    /// <summary>Reads a tileset from a <c>.tiles</c> file, or from the pictures in a folder that match <paramref name="pattern"/>.</summary>
    public static Tileset ReadTiles(string path, string pattern) =>
        Directory.Exists(path) ? TileImages.ReadFolder(path, pattern) : ProjectFile.LoadTileset(path);

    /// <summary>Adds the built-in tiles as a new tileset (see <see cref="UseTileset"/>).</summary>
    public bool ResetTiles() => UseTileset(BuiltInTiles.Create());

    /// <summary>Adds the built-in letters and digits (space, A-Z, 0-9) as a new tileset (see <see cref="UseTileset"/>).</summary>
    public bool AddLetters() => UseTileset(BuiltInTiles.Letters());

    /// <summary>
    /// Starts with the tilesets saved from the last run, before anything is done: no undo step, and the document, still empty,
    /// takes the selected tileset's tiles.
    /// </summary>
    public void StartWith(TilesetLibrary library)
    {
        ArgumentNullException.ThrowIfNull(library);
        Library = library;
        Document = new TileDocument(library.Current, Document.Palette, Document.Columns, Document.Rows);
        _origins = [];
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>
    /// Adds a tileset to the library and selects it, as one undo step. With a source picture, the picture is converted again with
    /// it; without one, when it cannot be read, or when <paramref name="convert"/> is false, the document is not changed.
    /// </summary>
    /// <returns>True when the picture was converted.</returns>
    public bool UseTileset(Tileset tileset, bool convert = true)
    {
        ArgumentNullException.ThrowIfNull(tileset);
        var library = Library.Add(tileset);
        var picture = convert ? PictureIfReadable() : null;
        if (picture is not null)
        {
            var converted = InSameDrawing(Convert(picture, tileset));
            Checkpoint();
            Library = library;
            Document = converted;
            FinishConversion();
        }
        else
        {
            Checkpoint(markDirty: false);
            Library = library;
        }

        ClampBrush();
        AppearanceChanged?.Invoke();
        return picture is not null;
    }

    /// <summary>Selects another tileset (no undo step: only what the panel offers changes).</summary>
    public void SelectTileset(int index)
    {
        Library = Library.Select(index);
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>Selects the next (1) or previous (-1) tileset, going round at the ends.</summary>
    public void StepTileset(int step)
    {
        Library = Library.Step(step);
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>Adds a copy of the selected tileset and selects it, as one undo step, so it can be changed and the original kept.</summary>
    public void CopyTileset()
    {
        var library = Library.Add(Tiles);
        Checkpoint(markDirty: false);
        Library = library;
        AppearanceChanged?.Invoke();
    }

    /// <summary>
    /// Generates a tileset for the source picture (<see cref="TileGenerator"/>, from <see cref="PreviewSamples"/> and the palette
    /// the next conversion uses), adds it to the library and selects it, as one undo step. The document is not changed.
    /// </summary>
    /// <param name="count">How many tiles to make, at most.</param>
    /// <param name="variety">How many pixels every two tiles differ by at least.</param>
    /// <returns>The tileset made.</returns>
    public Tileset GenerateTileset(int count, int variety)
    {
        if (Tiles.Width * Tiles.Height > TileGenerator.MaxPixels)
        {
            throw new InvalidOperationException(
                $"Tiles of {Tiles.Width} x {Tiles.Height} pixels are too large to generate; at most {TileGenerator.MaxPixels} pixels a tile.");
        }

        var samples = PreviewSamples() ?? throw new InvalidOperationException("There is no picture to make tiles for; use 'open <picture>' first.");
        var palette = Options().Palette ?? PaletteFitter.Fit(samples.Pixels, Math.Min(PaletteSize, MaxColors));
        var tileset = TileGenerator.Generate(samples, Tiles.Width, Tiles.Height, palette, count, variety);
        var library = Library.Add(tileset);
        Checkpoint(markDirty: false);
        Library = library;
        ClampBrush();
        AppearanceChanged?.Invoke();
        return tileset;
    }

    /// <summary>Deletes the selected tileset, as one undo step; the document keeps any tiles it uses from it.</summary>
    public void DeleteTileset()
    {
        var library = Library.RemoveCurrent();
        Checkpoint(markDirty: false);
        Library = library;
        ClampBrush();
        AppearanceChanged?.Invoke();
    }

    /// <summary>
    /// Replaces a tile of the selected tileset, and the document's copy of it that this tileset painted (or that no tileset has
    /// claimed yet), so cells painted with it change too; cells painted from other tilesets keep their shapes. A tile-editor stroke
    /// remembers the document once (<paramref name="checkpoint"/> on its first change).
    /// </summary>
    public void SetTile(int index, Tile tile, bool checkpoint = true)
    {
        ArgumentNullException.ThrowIfNull(tile);
        var old = Tiles[index];
        var copy = DocumentTileOf(old, Library.CurrentId);
        if (checkpoint)
        {
            // A tile the drawing does not use changes the tileset only, which leaves the document as saved.
            Checkpoint(markDirty: copy >= 0);
        }

        Library = Library.ReplaceCurrent(Tiles.Replace(index, tile));
        if (copy >= 0)
        {
            Document.Tileset = Document.Tileset.Replace(copy, tile);
            Claim(copy, Library.CurrentId);
        }

        AppearanceChanged?.Invoke();
    }

    /// <summary>Adds an empty tile to the selected tileset and returns its index.</summary>
    public int AddTile(string name)
    {
        var tileset = Tiles;
        EnsureRoomForTile();
        Checkpoint(markDirty: false);
        Library = Library.ReplaceCurrent(tileset.Add(new Tile(UniqueTileName(name), TileMask.Empty(tileset.Width, tileset.Height))));
        AppearanceChanged?.Invoke();
        return Tiles.Count - 1;
    }

    /// <summary>
    /// Adds a copy of a tile (from any tileset) at the end of the selected tileset and makes it the brush tile, as one undo step;
    /// the document is not changed.
    /// </summary>
    /// <returns>The index of the new tile.</returns>
    public int AddTile(Tile tile)
    {
        ArgumentNullException.ThrowIfNull(tile);
        var tileset = Tiles;
        EnsureRoomForTile();
        if (tile.Mask.Width != tileset.Width || tile.Mask.Height != tileset.Height)
        {
            throw new InvalidOperationException(
                $"Tile '{tile.Name}' is {tile.Mask.Width} x {tile.Mask.Height} pixels; this tileset takes tiles of {tileset.Width} x {tileset.Height}.");
        }

        Checkpoint(markDirty: false);
        Library = Library.ReplaceCurrent(tileset.Add(tile with { Name = UniqueTileName(tile.Name) }));
        Brush = Brush with { Tile = Tiles.Count - 1 };
        AppearanceChanged?.Invoke();
        return Tiles.Count - 1;
    }

    /// <summary>
    /// Deletes a tile of the selected tileset, as one undo step. The drawing keeps any copy of it, so no cell changes; the brush
    /// stays on its tile, or takes the tile now in the deleted tile's place.
    /// </summary>
    public void DeleteTile(int index)
    {
        var tileset = Tiles.Remove(index);
        Checkpoint(markDirty: false);
        Library = Library.ReplaceCurrent(tileset);
        Brush = Brush with { Tile = Math.Min(Brush.Tile > index ? Brush.Tile - 1 : Brush.Tile, Tiles.Count - 1) };
        AppearanceChanged?.Invoke();
    }

    /// <summary>
    /// Puts a copy of a tile of the selected tileset right after it, named "&lt;name&gt; copy" (with a number when that name is taken)
    /// so the two stay apart, and makes it the brush tile, as one undo step.
    /// </summary>
    /// <returns>The index of the copy.</returns>
    public int DuplicateTile(int index)
    {
        var tileset = Tiles;
        EnsureRoomForTile();
        var tile = tileset[index];
        Checkpoint(markDirty: false);
        Library = Library.ReplaceCurrent(tileset.Add(tile with { Name = UniqueTileName($"{tile.Name} copy") }).Move(tileset.Count, index + 1));
        Brush = Brush with { Tile = index + 1 };
        AppearanceChanged?.Invoke();
        return index + 1;
    }

    /// <summary>Moves a tile of the selected tileset to another place, as one undo step; the brush stays on its tile.</summary>
    public void MoveTile(int from, int to)
    {
        if (from == to)
        {
            return;
        }

        var tileset = Tiles.Move(from, to);
        Checkpoint(markDirty: false);
        Library = Library.ReplaceCurrent(tileset);
        var brush = Brush.Tile;
        Brush = Brush with
        {
            Tile = brush == from ? to
                : from < to && brush > from && brush <= to ? brush - 1
                : to < from && brush >= to && brush < from ? brush + 1
                : brush,
        };
        AppearanceChanged?.Invoke();
    }

    private void EnsureRoomForTile()
    {
        if (Tiles.Count >= Tileset.MaxTiles)
        {
            throw new InvalidOperationException($"A tileset holds at most {Tileset.MaxTiles} tiles.");
        }
    }

    // The drawing tells tiles apart by name and pixels, so a tile added to a tileset gets a name no tile of it has: the name
    // given, or with " 2", " 3", ... added. Two equal tiles would share the drawing's copy, and editing one would change the other.
    private string UniqueTileName(string name)
    {
        var names = Tiles.Tiles.Select(tile => tile.Name).ToHashSet(StringComparer.Ordinal);
        var unique = name;
        for (var number = 2; names.Contains(unique); number++)
        {
            unique = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{name} {number}");
        }

        return unique;
    }
}
