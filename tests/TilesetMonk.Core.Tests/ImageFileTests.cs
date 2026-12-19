using System.Buffers.Binary;
using System.Text;
using SkiaSharp;

namespace TilesetMonk.Tests;

public sealed class ImageFileTests
{
    [Fact]
    public void Load_Picture_ReadsSizeAndPixels()
    {
        var image = ImageFile.Load(TestData.File("tile-example1.png"));

        Assert.Equal(3, image.Width);
        Assert.Equal(5, image.Height);
        Assert.Equal(0x000000u, image[0, 0]);
        Assert.Equal(0xFFFFFFu, image[1, 0]);
    }

    [Fact]
    public void Load_TransparentPixels_BlendsOverBackground()
    {
        var image = ImageFile.Load(TestData.File("tile-example4.png"), background: 0x336699);

        Assert.Equal(0x336699u, image[0, 0]);
        Assert.Equal(0x000000u, image[1, 0]);
    }

    [Fact]
    public void Load_PictureLargerThanLimit_ThrowsInvalidDataBeforeDecoding()
    {
        // Only the header claims 20000 x 20000; refusing it must not need the memory for 400 megapixels.
        using var stream = new MemoryStream(PngHeader(20000, 20000));

        var error = Assert.Throws<InvalidDataException>(() => ImageFile.Load(stream));

        Assert.Contains("20000x20000", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_NotAPicture_ThrowsInvalidData()
    {
        using var stream = new MemoryStream("not a picture"u8.ToArray());

        Assert.Throws<InvalidDataException>(() => ImageFile.Load(stream));
    }

    // A PNG with a real header (IHDR) and an empty image (IDAT), enough for a decoder to read the size.
    private static byte[] PngHeader(int width, int height)
    {
        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = 2;
        Chunk(png, "IHDR", header);
        Chunk(png, "IDAT", [0x78, 0x9C, 0x03, 0x00, 0x00, 0x00, 0x00, 0x01]);
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void Chunk(MemoryStream png, string type, byte[] data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        png.Write(number);
        byte[] typed = [.. Encoding.ASCII.GetBytes(type), .. data];
        png.Write(typed);
        BinaryPrimitives.WriteUInt32BigEndian(number, Crc32(typed));
        png.Write(number);
    }

    private static uint Crc32(ReadOnlySpan<byte> bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }

    // A phone saves a picture as its sensor has it, and how to turn it. The picture here is 16 x 8 with a light top-left corner.
    [Theory]
    [InlineData(1, 16, 8, 0, 0)]
    [InlineData(2, 16, 8, 15, 0)]
    [InlineData(3, 16, 8, 15, 7)]
    [InlineData(4, 16, 8, 0, 7)]
    [InlineData(5, 8, 16, 0, 0)]
    [InlineData(6, 8, 16, 7, 0)]
    [InlineData(7, 8, 16, 7, 15)]
    [InlineData(8, 8, 16, 0, 15)]
    public void Load_TurnedPhoto_IsUpright(byte orientation, int width, int height, int x, int y)
    {
        using var bitmap = new SKBitmap(16, 8);
        bitmap.Erase(SKColors.Black);
        for (var i = 0; i < 16; i++)
        {
            bitmap.SetPixel(i % 4, i / 4, SKColors.White);
        }

        using var jpeg = bitmap.Encode(SKEncodedImageFormat.Jpeg, 100);
        var bytes = jpeg.ToArray();

        // After the first marker: an EXIF block with the orientation alone (tag 0x0112, one 16-bit number).
        byte[] exif =
        [
            0xFF, 0xE1, 0, 34, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0, (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8,
            0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, orientation, 0, 0, 0, 0, 0, 0,
        ];
        using var stream = new MemoryStream([.. bytes[..2], .. exif, .. bytes[2..]]);

        var image = ImageFile.Load(stream);
        stream.Position = 0;

        Assert.Equal((width, height), ImageFile.SizeOf(stream));
        Assert.Equal((width, height), (image.Width, image.Height));
        Assert.True((image[x, y] & 0xFF) > 200);
        Assert.True((image[width - 1 - x, height - 1 - y] & 0xFF) < 50);
    }

    // Phones save photos with a profile (Display P3): the numbers in the file then mean other colors than in sRGB.
    [Theory]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    public void Load_PictureWithAColorProfile_GivesTheColorsItShows(SKEncodedImageFormat format)
    {
        using var profile = SKColorSpace.CreateRgb(SKColorSpaceTransferFn.Srgb, SKColorSpaceXyz.DisplayP3);
        using var color = new SKPaint();
        color.Color = new SKColor(0xE6, 0x28, 0x1E);
        using var photo = new SKBitmap(new SKImageInfo(16, 16, SKColorType.Rgba8888, SKAlphaType.Opaque, profile));
        using (var canvas = new SKCanvas(photo))
        {
            canvas.DrawRect(0, 0, 16, 16, color);
        }

        using var encoded = photo.Encode(format, 100);
        using var stream = encoded.AsStream();

        var image = ImageFile.Load(stream);

        Assert.True(ColorMath.Distance(0xE6281E, image[8, 8]) < 60, ColorMath.ToHex(image[8, 8]));
    }
}
