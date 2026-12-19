using System.Text;
using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>
/// What the panel shows on the canvas: tile i of the selected tileset is the custom glyph U+E000 + i, and color i of the
/// palette shown is canvas color i. The drawing itself is a picture (<see cref="DocumentImage"/>), not glyphs.
/// </summary>
public static class CanvasMapping
{
    /// <summary>The canvas color of the outline color's swatch; <see cref="PaletteFor"/> fills it with the outline color.</summary>
    public static CellColor OutlineColor => UiColors.Outline;

    /// <summary>The glyph of a tile of the selected tileset, as the panel, the brush and the tile editor show it.</summary>
    public static Rune RuneFor(int tile) => new(CellCanvas.CustomGlyphFirst + tile);

    private static CellBitmap BitmapFor(TileMask mask)
    {
        var pixels = new bool[mask.Width * mask.Height];
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = mask.IsSet(i);
        }

        return new CellBitmap(mask.Width, mask.Height, pixels);
    }

    /// <summary>
    /// The canvas palette: the colors of the palette shown first, then any <paramref name="extra"/> colors (the color editor's), unused
    /// entries black, the interface colors at the top, and the outline color in the slot after them.
    /// </summary>
    public static ColorPalette PaletteFor(Palette palette, uint outlineColor, ReadOnlySpan<uint> extra = default)
    {
        if (palette.Count + extra.Length > Session.MaxColors)
        {
            throw new ArgumentException(
                $"The app shows at most {Session.MaxColors} colors; {palette.Count} and {extra.Length} more do not fit.", nameof(palette));
        }

        var colors = new uint[256];
        for (var i = 0; i < palette.Count; i++)
        {
            colors[i] = palette[i];
        }

        extra.CopyTo(colors.AsSpan(palette.Count));

        UiColors.Values.CopyTo(colors.AsSpan(UiColors.First));
        colors[UiColors.First + UiColors.OutlineOffset] = outlineColor;
        // The default background is the void color: cells in it are not painted, so the view shows the picture of the drawing
        // under them (and the void around it), while cells in the panel color stay painted over it.
        return new ColorPalette(colors, UiColors.Values[1], UiColors.Values[UiColors.VoidOffset]);
    }

    /// <summary>Makes every tile of the selected tileset a glyph on the canvas (and removes glyphs of tiles that are gone).</summary>
    public static void ApplyTileset(CellCanvas canvas, Tileset tileset)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(tileset);
        canvas.ClearGlyphs();
        for (var i = 0; i < tileset.Count; i++)
        {
            canvas.SetGlyph(RuneFor(i), BitmapFor(tileset[i].Mask));
        }
    }
}
