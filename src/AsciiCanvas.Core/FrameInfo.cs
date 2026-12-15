using System.Collections.Frozen;
using System.Text;

namespace AsciiCanvas;

/// <summary>Metadata for a presented frame.</summary>
/// <param name="Version">Increases with every <see cref="CellCanvas.Present"/> that published a change.</param>
/// <param name="CursorColumn">The column of the cursor.</param>
/// <param name="CursorRow">The row of the cursor.</param>
/// <param name="CursorVisible">True if the cursor should be shown.</param>
/// <param name="CursorShape">The shape of the cursor.</param>
/// <param name="CursorColor">The color of the cursor; <see cref="CellColor.Default"/> for the colors of the cell under it.</param>
public readonly record struct FrameInfo(
    long Version,
    int CursorColumn,
    int CursorRow,
    bool CursorVisible,
    CursorShape CursorShape,
    CellColor CursorColor = default)
{
    private readonly IReadOnlyDictionary<Rune, CellBitmap>? _glyphs;

    /// <summary>The custom glyphs presented with the frame (<see cref="CellCanvas.SetGlyph"/>), by rune. Never null.</summary>
    public IReadOnlyDictionary<Rune, CellBitmap> Glyphs
    {
        get => _glyphs ?? FrozenDictionary<Rune, CellBitmap>.Empty;
        init => _glyphs = value;
    }

    /// <summary>The palette presented with the frame (<see cref="CellCanvas.Palette"/>), or null to use the host's.</summary>
    public ColorPalette? Palette { get; init; }

    /// <summary>The outline of custom glyphs presented with the frame (<see cref="CellCanvas.GlyphOutline"/>), or null for none.</summary>
    public GlyphOutline? GlyphOutline { get; init; }

    /// <summary>The picture shown under the cells, or null for none (<see cref="CellCanvas.PictureLayer"/>).</summary>
    public PictureLayer? PictureLayer { get; init; }
}
