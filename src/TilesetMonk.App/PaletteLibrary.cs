namespace TilesetMonk.App;

/// <summary>
/// The palettes to paint with, and the one selected, whose colors the panel shows. One of them can be the picture palette
/// (<see cref="Picture"/>): the colors of the picture converted or the project opened, replaced by each conversion and not saved
/// in the data folder. Immutable: every change returns a new library, so an undo step can keep the library as it was. Each
/// palette has an id (<see cref="Ids"/>) that stays with it while it is changed, so the drawing can tell which palette painted
/// a color, also when two palettes hold the same colors.
/// </summary>
public sealed class PaletteLibrary
{
    /// <summary>The most palettes kept.</summary>
    public const int MaxSets = 99;

    /// <summary>Makes a library of saved palettes (1 to <see cref="MaxSets"/>), without a picture palette.</summary>
    /// <param name="sets">The palettes, in order.</param>
    /// <param name="selected">The index of the selected palette; out of range picks the nearest.</param>
    public PaletteLibrary(IEnumerable<Palette> sets, int selected = 0)
        : this([.. sets ?? throw new ArgumentNullException(nameof(sets))], null, selected, null)
    {
    }

    private PaletteLibrary(Palette[] sets, Guid[]? ids, int selected, int? picture)
    {
        if (sets.Length is 0 or > MaxSets)
        {
            throw new ArgumentException($"A library holds 1 to {MaxSets} palettes; got {sets.Length}.", nameof(sets));
        }

        Sets = sets;
        Ids = ids ?? [.. sets.Select(_ => Guid.NewGuid())];
        Selected = Math.Clamp(selected, 0, sets.Length - 1);
        Picture = picture;
    }

    public IReadOnlyList<Palette> Sets { get; }

    /// <summary>The id of each palette, in the order of <see cref="Sets"/>: new for each palette added, kept while it is changed.</summary>
    public IReadOnlyList<Guid> Ids { get; }

    public int Selected { get; }

    /// <summary>The index of the picture palette, or null when no picture or project has given one.</summary>
    public int? Picture { get; }

    /// <summary>The selected palette.</summary>
    public Palette Current => Sets[Selected];

    /// <summary>The id of the selected palette.</summary>
    public Guid CurrentId => Ids[Selected];

    /// <summary>True when the selected palette is the picture palette.</summary>
    public bool PictureSelected => Picture == Selected;

    public int Count => Sets.Count;

    /// <summary>The palettes kept in the data folder: all but the picture palette, in order.</summary>
    public IEnumerable<Palette> Saved => Sets.Where((_, i) => i != Picture);

    /// <summary>The same palettes with another one selected.</summary>
    public PaletteLibrary Select(int index) => new([.. Sets], [.. Ids], index, Picture);

    /// <summary>The next (<paramref name="step"/> 1) or previous (-1) palette, going round at the ends.</summary>
    public PaletteLibrary Step(int step) => Select((((Selected + step) % Count) + Count) % Count);

    /// <summary>The library with the selected palette replaced.</summary>
    public PaletteLibrary ReplaceCurrent(Palette palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        var sets = Sets.ToArray();
        sets[Selected] = palette;
        return new PaletteLibrary(sets, [.. Ids], Selected, Picture);
    }

    /// <summary>
    /// The library with <paramref name="palette"/> as the picture palette, selected: it replaces the picture palette there is (which
    /// keeps its id), or is added at the end.
    /// </summary>
    public PaletteLibrary WithPicture(Palette palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        if (Picture is { } index)
        {
            var sets = Sets.ToArray();
            sets[index] = palette;
            return new PaletteLibrary(sets, [.. Ids], index, index);
        }

        if (Count >= MaxSets)
        {
            // A full library gives the last palette's place to the picture.
            var sets = Sets.ToArray();
            sets[^1] = palette;
            Guid[] ids = [.. Ids];
            ids[^1] = Guid.NewGuid();
            return new PaletteLibrary(sets, ids, Count - 1, Count - 1);
        }

        return new PaletteLibrary([.. Sets, palette], [.. Ids, Guid.NewGuid()], Count, Count);
    }

    /// <summary>The library with <paramref name="palette"/> added at the end and selected, as a saved palette.</summary>
    /// <exception cref="InvalidOperationException">The library already holds <see cref="MaxSets"/> palettes.</exception>
    public PaletteLibrary Add(Palette palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        if (Count >= MaxSets)
        {
            throw new InvalidOperationException($"There are {MaxSets} palettes already, the most kept.");
        }

        return new PaletteLibrary([.. Sets, palette], [.. Ids, Guid.NewGuid()], Count, Picture);
    }

    /// <summary>The library without the selected palette; the one after it (or the new last one) is selected.</summary>
    /// <exception cref="InvalidOperationException">The library has only one palette.</exception>
    public PaletteLibrary RemoveCurrent()
    {
        if (Count == 1)
        {
            throw new InvalidOperationException("The last palette cannot be deleted.");
        }

        int? picture = Picture is not { } index || index == Selected ? null : index > Selected ? index - 1 : index;
        return new PaletteLibrary(
            [.. Sets.Where((_, i) => i != Selected)], [.. Ids.Where((_, i) => i != Selected)], Selected, picture);
    }
}
