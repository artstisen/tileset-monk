namespace TilesetMonk.App;

/// <summary>
/// The saved tilesets and the one selected, whose tiles the panel shows and painting uses. Immutable: every change returns a new
/// library, so an undo step can keep the library as it was. Each tileset has an id (<see cref="Ids"/>) that stays with it while
/// it is changed, so the drawing can tell which tileset painted a tile, also when two tilesets hold the same tiles.
/// </summary>
public sealed class TilesetLibrary
{
    /// <summary>The most tilesets kept.</summary>
    public const int MaxSets = 99;

    /// <summary>Makes a library of <paramref name="sets"/> (1 to <see cref="MaxSets"/>) with one selected.</summary>
    /// <param name="sets">The tilesets, in order.</param>
    /// <param name="selected">The index of the selected tileset; out of range picks the nearest.</param>
    public TilesetLibrary(IEnumerable<Tileset> sets, int selected = 0)
        : this([.. sets ?? throw new ArgumentNullException(nameof(sets))], null, selected)
    {
    }

    private TilesetLibrary(Tileset[] sets, Guid[]? ids, int selected)
    {
        if (sets.Length is 0 or > MaxSets)
        {
            throw new ArgumentException($"A library holds 1 to {MaxSets} tilesets; got {sets.Length}.", nameof(sets));
        }

        Sets = sets;
        Ids = ids ?? [.. sets.Select(_ => Guid.NewGuid())];
        Selected = Math.Clamp(selected, 0, sets.Length - 1);
    }

    public IReadOnlyList<Tileset> Sets { get; }

    /// <summary>The id of each tileset, in the order of <see cref="Sets"/>: new for each tileset added, kept while it is changed.</summary>
    public IReadOnlyList<Guid> Ids { get; }

    /// <summary>The id of the selected tileset.</summary>
    public Guid CurrentId => Ids[Selected];

    public int Selected { get; }

    /// <summary>The selected tileset.</summary>
    public Tileset Current => Sets[Selected];

    public int Count => Sets.Count;

    /// <summary>The same tilesets with another one selected.</summary>
    public TilesetLibrary Select(int index) => new([.. Sets], [.. Ids], index);

    /// <summary>The next (<paramref name="step"/> 1) or previous (-1) tileset, going round at the ends.</summary>
    public TilesetLibrary Step(int step) => Select((((Selected + step) % Count) + Count) % Count);

    /// <summary>The library with the selected tileset replaced.</summary>
    public TilesetLibrary ReplaceCurrent(Tileset tileset)
    {
        ArgumentNullException.ThrowIfNull(tileset);
        var sets = Sets.ToArray();
        sets[Selected] = tileset;
        return new TilesetLibrary(sets, [.. Ids], Selected);
    }

    /// <summary>The library with <paramref name="tileset"/> added at the end and selected.</summary>
    /// <exception cref="InvalidOperationException">The library already holds <see cref="MaxSets"/> tilesets.</exception>
    public TilesetLibrary Add(Tileset tileset)
    {
        ArgumentNullException.ThrowIfNull(tileset);
        if (Count >= MaxSets)
        {
            throw new InvalidOperationException($"There are {MaxSets} tilesets already, the most kept.");
        }

        return new TilesetLibrary([.. Sets, tileset], [.. Ids, Guid.NewGuid()], Count);
    }

    /// <summary>The library without the selected tileset; the one after it (or the new last one) is selected.</summary>
    /// <exception cref="InvalidOperationException">The library has only one tileset.</exception>
    public TilesetLibrary RemoveCurrent()
    {
        if (Count == 1)
        {
            throw new InvalidOperationException("The last tileset cannot be deleted.");
        }

        return new TilesetLibrary([.. Sets.Where((_, i) => i != Selected)], [.. Ids.Where((_, i) => i != Selected)], Selected);
    }
}
