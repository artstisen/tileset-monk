using System.Globalization;
using System.Security;

namespace TilesetMonk;

/// <summary>
/// Writes a document as SVG. One user unit is one tile pixel. Each tile used is defined once and placed with <c>&lt;use&gt;</c>
/// and a fill color, which keeps files small and lets other tools recolor a tile everywhere.
/// </summary>
public static class SvgExporter
{
    /// <summary>Writes the SVG to a file.</summary>
    /// <param name="document">The document.</param>
    /// <param name="path">The file to write; it is replaced if it exists.</param>
    /// <param name="options">How to draw the pixels; null for the defaults.</param>
    public static void Save(TileDocument document, string path, ExportOptions? options = null)
    {
        SafeFile.Write(path, stream =>
        {
            // Line feeds on every system, so the same drawing gives the same file on Windows and Linux.
            using var writer = new StreamWriter(stream, leaveOpen: true);
            writer.NewLine = "\n";
            Write(document, writer, options);
        });
    }

    /// <summary>Writes the SVG.</summary>
    /// <param name="document">The document.</param>
    /// <param name="writer">Where to write.</param>
    /// <param name="options">How to draw the pixels; null for the defaults.</param>
    public static void Write(TileDocument document, TextWriter writer, ExportOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(writer);
        options ??= new ExportOptions();
        options.Validate();

        var tileset = document.Tileset;
        var width = document.Columns * tileset.Width;
        var height = document.Rows * tileset.Height;
        var stones = options.Style != PixelStyle.Square;

        writer.Write(Invariant(
            $"""<svg xmlns="http://www.w3.org/2000/svg" width="{width * options.PixelSize}" height="{height * options.PixelSize}" viewBox="0 0 {width} {height}" """));
        writer.WriteLine(stones ? ">" : """shape-rendering="crispEdges">""");

        var used = new bool[tileset.Count];
        foreach (var cell in document.Cells)
        {
            used[cell.Tile] = true;
        }

        writer.WriteLine("<defs>");
        for (var t = 0; t < tileset.Count; t++)
        {
            if (used[t])
            {
                WriteTile(writer, t, tileset[t], options);
                if (document.Outline.Visible && tileset[t].Mask.SetCount > 0)
                {
                    WriteOutline(writer, t, tileset[t].Mask, document.Outline.Width, options);
                }
            }
        }

        writer.WriteLine("</defs>");

        if (stones)
        {
            writer.WriteLine(Invariant($"""<rect width="{width}" height="{height}" fill="{ColorMath.ToHex(options.GroutColor)}"/>"""));
        }
        else
        {
            WriteBackgrounds(writer, document);
        }

        WriteCells(writer, document, stones);
        if (document.Outline.Visible)
        {
            WriteOutlines(writer, document, stones);
        }

        writer.WriteLine("</svg>");
    }

    // Square style: set pixels next to each other in a row become one rectangle. Stone styles: one rounded rectangle per pixel,
    // in two groups, set ("t3") and clear ("t3c"), so the clear pixels can be drawn as stones in the background color.
    private static void WriteTile(TextWriter writer, int index, Tile tile, ExportOptions options)
    {
        var mask = tile.Mask;
        var name = SecurityElement.Escape(tile.Name);
        if (options.Style == PixelStyle.Square)
        {
            writer.WriteLine(Invariant($"""<g id="t{index}"><title>{name}</title>"""));
            for (var y = 0; y < mask.Height; y++)
            {
                var x = 0;
                while (x < mask.Width)
                {
                    if (!mask[x, y])
                    {
                        x++;
                        continue;
                    }

                    var start = x;
                    while (x < mask.Width && mask[x, y])
                    {
                        x++;
                    }

                    writer.WriteLine(Invariant($"""<rect x="{start}" y="{y}" width="{x - start}" height="1"/>"""));
                }
            }

            writer.WriteLine("</g>");
            return;
        }

        var inset = options.Gap / 2;
        var size = 1 - options.Gap;
        var radius = options.Style == PixelStyle.Rounded ? options.CornerRadius * size : 0;
        var corner = radius > 0 ? Invariant($""" rx="{N(radius)}" """).TrimEnd() : string.Empty;
        foreach (var set in (ReadOnlySpan<bool>)[true, false])
        {
            writer.WriteLine(Invariant($"""<g id="t{index}{(set ? string.Empty : "c")}"><title>{name}</title>"""));
            for (var y = 0; y < mask.Height; y++)
            {
                for (var x = 0; x < mask.Width; x++)
                {
                    if (mask[x, y] == set)
                    {
                        writer.WriteLine(Invariant($"""<rect x="{N(x + inset)}" y="{N(y + inset)}" width="{N(size)}" height="{N(size)}"{corner}/>"""));
                    }
                }
            }

            writer.WriteLine("</g>");
        }
    }

    // The outline of a tile ("t3o"), drawn over the tile. Square style: the strips along the inside edge of the shape. Stone
    // styles: a line inside the edge of each set stone (a rectangle with a stroke and no fill, inset by half the stroke).
    private static void WriteOutline(TextWriter writer, int index, TileMask mask, double width, ExportOptions options)
    {
        writer.WriteLine(Invariant($"""<g id="t{index}o">"""));
        if (options.Style == PixelStyle.Square)
        {
            foreach (var strip in mask.Outline(width))
            {
                writer.WriteLine(Invariant(
                    $"""<rect x="{N(strip.X)}" y="{N(strip.Y)}" width="{N(strip.Width)}" height="{N(strip.Height)}"/>"""));
            }
        }
        else
        {
            var size = 1 - options.Gap;
            var stroke = Math.Min(width, size / 2);
            var inset = (options.Gap / 2) + (stroke / 2);
            var side = size - stroke;
            var radius = options.Style == PixelStyle.Rounded ? Math.Max(0, (options.CornerRadius * size) - (stroke / 2)) : 0;
            var corner = radius > 0 ? Invariant($""" rx="{N(radius)}" """).TrimEnd() : string.Empty;
            for (var y = 0; y < mask.Height; y++)
            {
                for (var x = 0; x < mask.Width; x++)
                {
                    if (mask[x, y])
                    {
                        writer.WriteLine(Invariant(
                            $"""<rect x="{N(x + inset)}" y="{N(y + inset)}" width="{N(side)}" height="{N(side)}"{corner} fill="none" stroke-width="{N(stroke)}"/>"""));
                    }
                }
            }
        }

        writer.WriteLine("</g>");
    }

    // All outlines in one group with the color set once: other tools can change the color of every outline in one place.
    // A cell in one color is outlined too (the outline then shows the shape); a tile with no set pixels has nothing to outline.
    private static void WriteOutlines(TextWriter writer, TileDocument document, bool stones)
    {
        var color = ColorMath.ToHex(document.Outline.Color);
        writer.WriteLine(stones ? $"""<g stroke="{color}">""" : $"""<g fill="{color}">""");
        for (var row = 0; row < document.Rows; row++)
        {
            for (var column = 0; column < document.Columns; column++)
            {
                var cell = document[column, row];
                if (document.Tileset[cell.Tile].Mask.SetCount > 0)
                {
                    writer.WriteLine(Invariant(
                        $"""<use href="#t{cell.Tile}o" x="{column * document.Tileset.Width}" y="{row * document.Tileset.Height}"/>"""));
                }
            }
        }

        writer.WriteLine("</g>");
    }

    // Neighbouring cells with the same background color share one rectangle.
    private static void WriteBackgrounds(TextWriter writer, TileDocument document)
    {
        var tw = document.Tileset.Width;
        var th = document.Tileset.Height;
        writer.WriteLine("<g>");
        for (var row = 0; row < document.Rows; row++)
        {
            var column = 0;
            while (column < document.Columns)
            {
                var color = document.Palette[document[column, row].Background];
                var start = column;
                while (column < document.Columns && document.Palette[document[column, row].Background] == color)
                {
                    column++;
                }

                writer.WriteLine(Invariant(
                    $"""<rect x="{start * tw}" y="{row * th}" width="{(column - start) * tw}" height="{th}" fill="{ColorMath.ToHex(color)}"/>"""));
            }
        }

        writer.WriteLine("</g>");
    }

    private static void WriteCells(TextWriter writer, TileDocument document, bool stones)
    {
        var tileset = document.Tileset;
        var pixels = tileset.Width * tileset.Height;
        writer.WriteLine("<g>");
        for (var row = 0; row < document.Rows; row++)
        {
            for (var column = 0; column < document.Columns; column++)
            {
                var cell = document[column, row];
                var setCount = tileset[cell.Tile].Mask.SetCount;
                var x = column * tileset.Width;
                var y = row * tileset.Height;
                var fg = ColorMath.ToHex(document.Palette[cell.Foreground]);
                var bg = ColorMath.ToHex(document.Palette[cell.Background]);
                if (stones && setCount < pixels)
                {
                    writer.WriteLine(Invariant($"""<use href="#t{cell.Tile}c" x="{x}" y="{y}" fill="{bg}"/>"""));
                }

                // In square style a tile in its background color is invisible, so it is left out.
                if (setCount > 0 && (stones || fg != bg))
                {
                    writer.WriteLine(Invariant($"""<use href="#t{cell.Tile}" x="{x}" y="{y}" fill="{fg}"/>"""));
                }
            }
        }

        writer.WriteLine("</g>");
    }

    private static string N(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static string Invariant(FormattableString text) => FormattableString.Invariant(text);
}
