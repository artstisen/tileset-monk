using SkiaSharp;

namespace TilesetMonk;

/// <summary>Draws a document as a picture, at <see cref="ExportOptions.PixelSize"/> output pixels per tile pixel.</summary>
public static class PngExporter
{
    /// <summary>The largest width or height of an exported picture, in pixels.</summary>
    public const int MaxDimension = 32768;

    /// <summary>Writes the picture as a PNG file.</summary>
    /// <param name="document">The document.</param>
    /// <param name="path">The file to write; it is replaced if it exists.</param>
    /// <param name="options">How to draw the pixels; null for the defaults.</param>
    public static void Save(TileDocument document, string path, ExportOptions? options = null)
    {
        using var bitmap = Draw(document, options ?? new ExportOptions());
        ImageFile.SavePng(bitmap, path);
    }

    /// <summary>Draws the picture in memory (for previews and tests).</summary>
    /// <param name="document">The document.</param>
    /// <param name="options">How to draw the pixels; null for the defaults.</param>
    /// <returns>The picture.</returns>
    public static RgbImage Render(TileDocument document, ExportOptions? options = null)
    {
        using var bitmap = Draw(document, options ?? new ExportOptions());
        var image = new RgbImage(bitmap.Width, bitmap.Height);
        var source = bitmap.GetPixelSpan();
        var target = image.WritablePixels;
        for (var i = 0; i < target.Length; i++)
        {
            var o = i * 4;
            target[i] = (uint)((source[o] << 16) | (source[o + 1] << 8) | source[o + 2]);
        }

        return image;
    }

    private static SKBitmap Draw(TileDocument document, ExportOptions options)
    {
        ArgumentNullException.ThrowIfNull(document);
        options.Validate();
        var tileset = document.Tileset;
        var size = options.PixelSize;
        var width = (long)document.Columns * tileset.Width * size;
        var height = (long)document.Rows * tileset.Height * size;
        if (width > MaxDimension || height > MaxDimension)
        {
            throw new ArgumentException(
                $"The picture would be {width}x{height} pixels; at most {MaxDimension} each way. Use a smaller PixelSize.", nameof(options));
        }

        var bitmap = new SKBitmap(new SKImageInfo((int)width, (int)height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var canvas = new SKCanvas(bitmap);
        using var paint = new SKPaint();
        paint.IsAntialias = options.Style == PixelStyle.Rounded;

        if (options.Style == PixelStyle.Square)
        {
            DrawSquares(canvas, paint, document, size);
        }
        else
        {
            canvas.Clear(ToSk(options.GroutColor));
            DrawStones(canvas, paint, document, options);
        }

        if (document.Outline.Visible)
        {
            DrawOutlines(canvas, document, options);
        }

        canvas.Flush();
        return bitmap;
    }

    private static void DrawSquares(SKCanvas canvas, SKPaint paint, TileDocument document, int size)
    {
        var tileset = document.Tileset;
        for (var row = 0; row < document.Rows; row++)
        {
            for (var column = 0; column < document.Columns; column++)
            {
                var cell = document[column, row];
                var mask = tileset[cell.Tile].Mask;
                var left = column * tileset.Width * size;
                var top = row * tileset.Height * size;
                paint.Color = ToSk(document.Palette[cell.Background]);
                canvas.DrawRect(left, top, tileset.Width * size, tileset.Height * size, paint);
                if (cell.Foreground == cell.Background)
                {
                    continue;
                }

                paint.Color = ToSk(document.Palette[cell.Foreground]);
                for (var y = 0; y < mask.Height; y++)
                {
                    for (var x = 0; x < mask.Width; x++)
                    {
                        if (mask[x, y])
                        {
                            canvas.DrawRect(left + (x * size), top + (y * size), size, size, paint);
                        }
                    }
                }
            }
        }
    }

    // Each pixel is a stone inset from its square. Without rounding, the inset is whole pixels, so stones have sharp edges.
    private static void DrawStones(SKCanvas canvas, SKPaint paint, TileDocument document, ExportOptions options)
    {
        var tileset = document.Tileset;
        var size = options.PixelSize;
        float inset, stone, radius;
        if (options.Style == PixelStyle.Rounded)
        {
            inset = (float)(options.Gap * size / 2);
            stone = size - (2 * inset);
            radius = (float)(options.CornerRadius * stone);
        }
        else
        {
            var gap = (int)Math.Round(options.Gap * size);
            inset = (float)Math.Floor(gap / 2.0);
            stone = size - gap;
            radius = 0;
        }

        for (var row = 0; row < document.Rows; row++)
        {
            for (var column = 0; column < document.Columns; column++)
            {
                var cell = document[column, row];
                var mask = tileset[cell.Tile].Mask;
                var fg = ToSk(document.Palette[cell.Foreground]);
                var bg = ToSk(document.Palette[cell.Background]);
                for (var y = 0; y < mask.Height; y++)
                {
                    for (var x = 0; x < mask.Width; x++)
                    {
                        paint.Color = mask[x, y] ? fg : bg;
                        var rect = SKRect.Create(
                            (((column * tileset.Width) + x) * size) + inset,
                            (((row * tileset.Height) + y) * size) + inset,
                            stone,
                            stone);
                        if (radius > 0)
                        {
                            canvas.DrawRoundRect(rect, radius, radius, paint);
                        }
                        else
                        {
                            canvas.DrawRect(rect, paint);
                        }
                    }
                }
            }
        }
    }

    // The outline over the cells: strips inside the shape (square style) or a line inside each set stone (stone styles).
    // Square and gap lines are whole output pixels (at least one), so they stay sharp; rounded stones are drawn smoothed.
    private static void DrawOutlines(SKCanvas canvas, TileDocument document, ExportOptions options)
    {
        var tileset = document.Tileset;
        var size = options.PixelSize;
        var outline = document.Outline;
        using var paint = new SKPaint();
        paint.Color = ToSk(outline.Color);
        paint.IsAntialias = options.Style == PixelStyle.Rounded;
        var thickness = Math.Max(1, Math.Round(outline.Width * size));
        var strips = new IReadOnlyList<PixelRect>?[tileset.Count];

        float stoneInset = 0, stoneSide = 0, radius = 0;
        if (options.Style != PixelStyle.Square)
        {
            float inset, stone;
            if (options.Style == PixelStyle.Rounded)
            {
                inset = (float)(options.Gap * size / 2);
                stone = size - (2 * inset);
            }
            else
            {
                var gap = (int)Math.Round(options.Gap * size);
                inset = (float)Math.Floor(gap / 2.0);
                stone = size - gap;
            }

            var stroke = (float)Math.Min(options.Style == PixelStyle.Rounded ? outline.Width * size : thickness, stone / 2);
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = stroke;
            stoneInset = inset + (stroke / 2);
            stoneSide = stone - stroke;
            radius = options.Style == PixelStyle.Rounded ? Math.Max(0, (float)(options.CornerRadius * stone) - (stroke / 2)) : 0;
        }

        for (var row = 0; row < document.Rows; row++)
        {
            for (var column = 0; column < document.Columns; column++)
            {
                var cell = document[column, row];
                var mask = tileset[cell.Tile].Mask;
                if (mask.SetCount == 0 || document.Palette[cell.Foreground] == document.Palette[cell.Background])
                {
                    continue;
                }

                var left = column * tileset.Width * size;
                var top = row * tileset.Height * size;
                if (options.Style == PixelStyle.Square)
                {
                    strips[cell.Tile] ??= mask.Outline(Math.Min(0.5, thickness / size));
                    foreach (var strip in strips[cell.Tile]!)
                    {
                        canvas.DrawRect(
                            (float)(left + (strip.X * size)), (float)(top + (strip.Y * size)), (float)(strip.Width * size), (float)(strip.Height * size), paint);
                    }

                    continue;
                }

                for (var y = 0; y < mask.Height; y++)
                {
                    for (var x = 0; x < mask.Width; x++)
                    {
                        if (mask[x, y])
                        {
                            var rect = SKRect.Create(left + (x * size) + stoneInset, top + (y * size) + stoneInset, stoneSide, stoneSide);
                            canvas.DrawRoundRect(rect, radius, radius, paint);
                        }
                    }
                }
            }
        }
    }

    private static SKColor ToSk(uint color) => new((byte)(color >> 16), (byte)(color >> 8), (byte)color);
}
