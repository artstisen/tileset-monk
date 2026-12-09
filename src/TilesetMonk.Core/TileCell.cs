namespace TilesetMonk;

/// <summary>One cell of a <see cref="TileDocument"/>: which tile it shows, and in which palette colors.</summary>
/// <param name="Tile">The index of the tile in the document's <see cref="Tileset"/>.</param>
/// <param name="Foreground">The palette index for the tile's set pixels.</param>
/// <param name="Background">The palette index for the tile's clear pixels.</param>
public readonly record struct TileCell(int Tile, byte Foreground, byte Background)
{
    /// <summary>
    /// This cell with two colors that look different when the tile has a shape (set and clear pixels) and both colors look the
    /// same, so the shape stays visible (<see cref="Palette.Contrasting"/>). Empty and full tiles show one color, so they are
    /// left as they are.
    /// </summary>
    /// <param name="mask">The pixels of the cell's tile.</param>
    /// <param name="palette">The colors the cell refers to.</param>
    /// <returns>The cell, with any foreground changed.</returns>
    public TileCell WithVisibleShape(TileMask mask, Palette palette)
    {
        ArgumentNullException.ThrowIfNull(mask);
        ArgumentNullException.ThrowIfNull(palette);
        var hasShape = mask.SetCount > 0 && mask.SetCount < mask.Width * mask.Height;
        return hasShape && palette[Foreground] == palette[Background]
            ? this with { Foreground = palette.Contrasting(Background) }
            : this;
    }
}
