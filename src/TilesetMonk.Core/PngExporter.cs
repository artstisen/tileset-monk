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

    private static SKColor ToSk(uint color) => new((byte)(color >> 16), (byte)(color >> 8), (byte)color);
}
