using System.Buffers.Binary;
using System.Text;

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
}
