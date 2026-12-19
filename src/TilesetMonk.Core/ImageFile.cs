using System.Runtime.InteropServices;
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
        using var bitmap = DecodeRgba(stream, out var incomplete);
        var image = new RgbImage(bitmap.Width, bitmap.Height) { IsIncomplete = incomplete };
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

    /// <summary>The width and height <see cref="Load(string, uint)"/> would give, read from the start of the file without decoding it.</summary>
    /// <param name="path">The file to read.</param>
    /// <returns>The size in pixels.</returns>
    /// <exception cref="InvalidDataException">The file is not a picture Skia can decode.</exception>
    public static (int Width, int Height) SizeOf(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        using var stream = File.OpenRead(path);
        return SizeOf(stream);
    }

    /// <summary>The width and height <see cref="Load(Stream, uint)"/> would give.</summary>
    /// <param name="stream">The encoded picture.</param>
    /// <returns>The size in pixels.</returns>
    /// <exception cref="InvalidDataException">The data is not a picture Skia can decode.</exception>
    public static (int Width, int Height) SizeOf(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var data = SKData.Create(stream);
        using var codec = OpenCodec(data);
        return IsTurned(codec.EncodedOrigin) ? (codec.Info.Height, codec.Info.Width) : (codec.Info.Width, codec.Info.Height);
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

    /// <summary>
    /// Decodes to unpremultiplied RGBA, so pixel bytes are R, G, B, A on every platform, and turns a photo upright that was saved
    /// as the camera was held (the orientation in the EXIF data of a JPEG or WebP; Skia does not tell it for a PNG).
    /// </summary>
    internal static SKBitmap DecodeRgba(Stream stream, long maxPixels = MaxPixels) => DecodeRgba(stream, out _, maxPixels);

    private static SKBitmap DecodeRgba(Stream stream, out bool incomplete, long maxPixels = MaxPixels)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var data = SKData.Create(stream);
        using var codec = OpenCodec(data);
        if ((long)codec.Info.Width * codec.Info.Height > maxPixels)
        {
            throw new InvalidDataException(
                $"The picture is {codec.Info.Width}x{codec.Info.Height} pixels; at most {maxPixels / 1_000_000} megapixels are allowed.");
        }

        // In sRGB, whatever profile the file has (phones save photos in Display P3): the app has only numbers, without a profile.
        using var srgb = SKColorSpace.CreateSrgb();
        var info = codec.Info.WithColorType(SKColorType.Rgba8888).WithAlphaType(SKAlphaType.Unpremul).WithColorSpace(srgb);
        var bitmap = new SKBitmap(info);
        var result = codec.GetPixels(info, bitmap.GetPixels());
        incomplete = result == SKCodecResult.IncompleteInput;
        if (!incomplete && result != SKCodecResult.Success)
        {
            bitmap.Dispose();
            throw new InvalidDataException($"The picture could not be decoded ({result}).");
        }

        return codec.EncodedOrigin == SKEncodedOrigin.TopLeft ? bitmap : Upright(bitmap, codec.EncodedOrigin);
    }

    private static SKCodec OpenCodec(SKData? data) =>
        (data is null ? null : SKCodec.Create(data)) ?? throw new InvalidDataException("The data is not a picture in a known format.");

    // True when width and height change places.
    private static bool IsTurned(SKEncodedOrigin origin) =>
        origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

    // The origin says where the first row and column of the file belong, such as RightTop: the first row is the right side.
    private static SKBitmap Upright(SKBitmap saved, SKEncodedOrigin origin)
    {
        using (saved)
        {
            var (width, height) = (saved.Width, saved.Height);
            var upright = new SKBitmap(IsTurned(origin) ? saved.Info.WithSize(height, width) : saved.Info);
            var source = MemoryMarshal.Cast<byte, uint>(saved.GetPixelSpan());
            var target = MemoryMarshal.Cast<byte, uint>(upright.GetPixelSpan());
            for (var y = 0; y < upright.Height; y++)
            {
                for (var x = 0; x < upright.Width; x++)
                {
                    var (fromX, fromY) = origin switch
                    {
                        SKEncodedOrigin.TopRight => (width - 1 - x, y),
                        SKEncodedOrigin.BottomRight => (width - 1 - x, height - 1 - y),
                        SKEncodedOrigin.BottomLeft => (x, height - 1 - y),
                        SKEncodedOrigin.LeftTop => (y, x),
                        SKEncodedOrigin.RightTop => (y, height - 1 - x),
                        SKEncodedOrigin.RightBottom => (width - 1 - y, height - 1 - x),
                        SKEncodedOrigin.LeftBottom => (width - 1 - y, x),
                        _ => (x, y),
                    };
                    target[(y * upright.Width) + x] = source[(fromY * width) + fromX];
                }
            }

            return upright;
        }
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
