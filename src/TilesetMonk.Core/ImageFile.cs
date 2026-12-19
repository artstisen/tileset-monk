using SkiaSharp;

namespace TilesetMonk;

/// <summary>Reads and writes picture files (PNG, JPEG, WebP, BMP, GIF and whatever else Skia decodes; PNG for writing).</summary>
public static class ImageFile
{
    /// <summary>The most pixels a picture may have (about 100 megapixels), so a huge or forged file cannot use up the memory.</summary>
    public const long MaxPixels = 100_000_000;

    /// <summary>Reads a picture. Transparent parts are blended over <paramref name="background"/>.</summary>
    /// <param name="path">The file to read.</param>
    /// <param name="background">The color under transparent pixels, as 0xRRGGBB.</param>
    /// <returns>The picture.</returns>
    /// <exception cref="InvalidDataException">The file is not a picture Skia can decode.</exception>
    public static RgbImage Load(string path, uint background = 0x000000)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        using var stream = File.OpenRead(path);
        return Load(stream, background);
    }

    /// <summary>Reads a picture from a stream. Transparent parts are blended over <paramref name="background"/>.</summary>
    /// <param name="stream">The encoded picture.</param>
    /// <param name="background">The color under transparent pixels, as 0xRRGGBB.</param>
    /// <returns>The picture.</returns>
    /// <exception cref="InvalidDataException">The data is not a picture Skia can decode.</exception>
    public static RgbImage Load(Stream stream, uint background = 0x000000)
    {
        using var bitmap = DecodeRgba(stream);
        var image = new RgbImage(bitmap.Width, bitmap.Height);
        var source = bitmap.GetPixelSpan();
        var target = image.WritablePixels;
        var br = (int)((background >> 16) & 0xFF);
        var bg = (int)((background >> 8) & 0xFF);
        var bb = (int)(background & 0xFF);
        for (var i = 0; i < target.Length; i++)
        {
            var o = i * 4;
            int a = source[o + 3];
            var r = Blend(source[o], br, a);
            var g = Blend(source[o + 1], bg, a);
            var b = Blend(source[o + 2], bb, a);
            target[i] = (uint)((r << 16) | (g << 8) | b);
        }

        return image;
    }

    /// <summary>Writes a picture as PNG.</summary>
    /// <param name="image">The picture.</param>
    /// <param name="path">The file to write; it is replaced if it exists.</param>
    public static void SavePng(RgbImage image, string path)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentException.ThrowIfNullOrEmpty(path);
        using var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        var target = bitmap.GetPixelSpan();
        var source = image.Pixels;
        for (var i = 0; i < source.Length; i++)
        {
            var o = i * 4;
            target[o] = (byte)(source[i] >> 16);
            target[o + 1] = (byte)(source[i] >> 8);
            target[o + 2] = (byte)source[i];
            target[o + 3] = 0xFF;
        }

        SavePng(bitmap, path);
    }

    /// <summary>Decodes to unpremultiplied RGBA, so pixel bytes are R, G, B, A on every platform.</summary>
    internal static SKBitmap DecodeRgba(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var data = SKData.Create(stream);
        using var codec = data is null ? null : SKCodec.Create(data);
        if (codec is null)
        {
            throw new InvalidDataException("The data is not a picture in a known format.");
        }

        if ((long)codec.Info.Width * codec.Info.Height > MaxPixels)
        {
            throw new InvalidDataException(
                $"The picture is {codec.Info.Width}x{codec.Info.Height} pixels; at most 100 megapixels are allowed.");
        }

        var info = codec.Info.WithColorType(SKColorType.Rgba8888).WithAlphaType(SKAlphaType.Unpremul);
        var bitmap = new SKBitmap(info);
        var result = codec.GetPixels(info, bitmap.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            bitmap.Dispose();
            throw new InvalidDataException($"The picture could not be decoded ({result}).");
        }

        return bitmap;
    }

    internal static void SavePng(SKBitmap bitmap, string path, ExportMetadata? metadata = null)
    {
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException("Skia could not encode the picture as PNG.");
        if (metadata is null)
        {
            SafeFile.Write(path, data.SaveTo);
            return;
        }

        var png = data.ToArray();
        SafeFile.Write(path, stream => PngMetadata.Write(stream, png, metadata));
    }

    private static int Blend(int color, int background, int alpha) => ((color * alpha) + (background * (255 - alpha)) + 127) / 255;
}
