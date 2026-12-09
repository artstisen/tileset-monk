using System.Text;
using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>How a document is shown on the canvas: tile i is the custom glyph U+E000 + i, palette index i is canvas color i.</summary>
public static class CanvasMapping
{
    /// <summary>The canvas color the outline of the tiles is drawn in; <see cref="PaletteFor"/> fills it with the document's outline color.</summary>
    public static CellColor OutlineColor => UiColors.Outline;

    public static Rune RuneFor(int tile) => new(CellCanvas.CustomGlyphFirst + tile);

    public static CellStyle StyleFor(TileCell cell) => new(CellColor.FromIndex(cell.Foreground), CellColor.FromIndex(cell.Background));

    public static CellBitmap BitmapFor(TileMask mask)
    {
        var pixels = new bool[mask.Width * mask.Height];
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = mask.IsSet(i);
        }

        return new CellBitmap(mask.Width, mask.Height, pixels);
    }

    /// <summary>
    /// The canvas palette: the document's colors first, then any <paramref name="extra"/> colors (the color editor's), unused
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
        return new ColorPalette(colors, UiColors.Values[1], UiColors.Values[0]);
    }

    /// <summary>Makes every tile of the tileset a glyph on the canvas (and removes glyphs of tiles that are gone).</summary>
    public static void ApplyTileset(CellCanvas canvas, Tileset tileset)
    {
        canvas.ClearGlyphs();
        for (var i = 0; i < tileset.Count; i++)
        {
            canvas.SetGlyph(RuneFor(i), BitmapFor(tileset[i].Mask));
        }
    }
}
