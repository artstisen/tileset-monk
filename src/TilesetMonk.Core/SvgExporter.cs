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

        var place = ExportPlace.For(document, options);
        document = place.Document;
        var tileset = document.Tileset;
        var width = document.Columns * tileset.Width;
        var height = document.Rows * tileset.Height;
        var stones = options.Style != PixelStyle.Square;

        // The size and the edges in tile pixels.
        var (boxX, boxY) = (0 - ((double)place.Left / place.PixelSize), 0 - ((double)place.Top / place.PixelSize));
        var (boxWidth, boxHeight) = ((double)place.Width / place.PixelSize, (double)place.Height / place.PixelSize);

        writer.Write(Invariant(
            $"""<svg xmlns="http://www.w3.org/2000/svg" width="{place.Width}" height="{place.Height}" viewBox="{N(boxX)} {N(boxY)} {N(boxWidth)} {N(boxHeight)}" """));
        writer.WriteLine(stones ? ">" : """shape-rendering="crispEdges">""");
        if (options.Metadata is { IsEmpty: false } metadata)
        {
            if (metadata.Title is not null)
            {
                writer.WriteLine($"<title>{SecurityElement.Escape(metadata.Title)}</title>");
            }

            writer.WriteLine($"<metadata>{metadata.ToRdf()}</metadata>");
        }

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

        var pixels = document.PixelsVisible && !document.Pixels.IsEmpty;
        if (pixels && stones)
        {
            writer.WriteLine(Stone(0, 0, options, " id=\"p\""));
        }

        // A frame that cuts through tiles: what is outside is not drawn, also where the picture is placed in another one.
        var box = Invariant($"""x="{N(boxX)}" y="{N(boxY)}" width="{N(boxWidth)}" height="{N(boxHeight)}" """).TrimEnd();
        if (place.Cuts)
        {
            writer.WriteLine($"""<clipPath id="frame"><rect {box}/></clipPath>""");
        }

        writer.WriteLine("</defs>");

        if (options.Size is not null)
        {
            writer.WriteLine($"""<rect {box} fill="{ColorMath.ToHex(place.EdgeColor)}"/>""");
        }

        if (place.Cuts)
        {
            writer.WriteLine("""<g clip-path="url(#frame)">""");
        }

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

        if (pixels)
        {
            WritePixels(writer, document.Pixels, options);
        }

        if (place.Cuts)
        {
            writer.WriteLine("</g>");
        }

        writer.WriteLine("</svg>");
    }

    // The pixel layer over everything, by color, so other tools can change a color in one place. Square style: one path of the runs
    // of each color. Stone styles: grout under all pixels, so no edge of the tiles or outlines below shows, and then a stone each.
    private static void WritePixels(TextWriter writer, PixelLayer pixels, ExportOptions options)
    {
        var runs = pixels.Runs().ToList();
        var square = options.Style == PixelStyle.Square;
        writer.WriteLine("""<g id="pixels">""");
        if (!square)
        {
            WriteRuns(writer, runs, options.GroutColor);
        }

        foreach (var color in runs.GroupBy(run => run.Color))
        {
            if (square)
            {
                WriteRuns(writer, color, color.Key);
                continue;
            }

            writer.WriteLine($"""<g fill="{ColorMath.ToHex(color.Key)}">""");
            foreach (var run in color)
            {
                for (var x = run.X; x < run.X + run.Length; x++)
                {
                    writer.WriteLine(Invariant($"""<use href="#p" x="{x}" y="{run.Y}"/>"""));
                }
            }

            writer.WriteLine("</g>");
        }

        writer.WriteLine("</g>");
    }

    private static void WriteRuns(TextWriter writer, IEnumerable<PixelRun> runs, uint color)
    {
        writer.Write($"<path fill=\"{ColorMath.ToHex(color)}\" d=\"");
        foreach (var run in runs)
        {
            writer.Write(Invariant($"M{run.X} {run.Y}h{run.Length}v1h-{run.Length}z"));
        }

        writer.WriteLine("\"/>");
    }

    // A pixel as a stone, inset from its square.
    private static string Stone(int x, int y, ExportOptions options, string attributes = "")
    {
        var inset = options.Gap / 2;
        var size = 1 - options.Gap;
        var radius = options.Style == PixelStyle.Rounded ? options.CornerRadius * size : 0;
        var corner = radius > 0 ? Invariant($" rx=\"{N(radius)}\"") : string.Empty;
        return Invariant($"<rect{attributes} x=\"{N(x + inset)}\" y=\"{N(y + inset)}\" width=\"{N(size)}\" height=\"{N(size)}\"{corner}/>");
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

        foreach (var set in (ReadOnlySpan<bool>)[true, false])
        {
            writer.WriteLine(Invariant($"""<g id="t{index}{(set ? string.Empty : "c")}"><title>{name}</title>"""));
            for (var y = 0; y < mask.Height; y++)
            {
                for (var x = 0; x < mask.Width; x++)
                {
                    if (mask[x, y] == set)
                    {
                        writer.WriteLine(Stone(x, y, options));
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
