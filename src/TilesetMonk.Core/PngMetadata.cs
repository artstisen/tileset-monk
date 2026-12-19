using System.Buffers.Binary;
using System.Text;

namespace TilesetMonk;

/// <summary>
/// Puts <see cref="ExportMetadata"/> into an encoded PNG, as text chunks after the header: the fields PNG names for it (Title,
/// Author, Copyright, Software), and XMP, which other image programs read.
/// </summary>
internal static class PngMetadata
{
    // The signature (8 bytes) and the IHDR chunk (length, name, 13 bytes of data and checksum), which comes first in every PNG.
    private const int HeaderLength = 8 + 4 + 4 + 13 + 4;

    private static readonly uint[] _crcTable = MakeCrcTable();

    /// <summary>Writes <paramref name="png"/> with the metadata in it.</summary>
    public static void Write(Stream stream, ReadOnlySpan<byte> png, ExportMetadata metadata)
    {
        stream.Write(png[..HeaderLength]);
        foreach (var (name, text) in (ReadOnlySpan<(string, string?)>)
            [("Title", metadata.Title), ("Author", metadata.Author), ("Copyright", metadata.Copyright), ("Software", metadata.Software)])
        {
            if (text is not null)
            {
                WriteText(stream, name, text);
            }
        }

        if (!metadata.IsEmpty)
        {
            WriteInternationalText(
                stream,
                "XML:com.adobe.xmp",
                $"<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\">{metadata.ToRdf()}</x:xmpmeta><?xpacket end=\"r\"?>");
        }

        stream.Write(png[HeaderLength..]);
    }

    // tEXt holds Latin-1 and is read most widely; other characters need iTXt, in UTF-8.
    private static void WriteText(Stream stream, string name, string text)
    {
        if (text.All(c => c is >= ' ' and <= '~' or >= '\u00A0' and <= '\u00FF'))
        {
            WriteChunk(stream, "tEXt", Encoding.Latin1.GetBytes($"{name}\0{text}"));
        }
        else
        {
            WriteInternationalText(stream, name, text);
        }
    }

    // Keyword, not compressed (two zeros), no language and no translated keyword (an empty text each), and the text.
    private static void WriteInternationalText(Stream stream, string name, string text) =>
        WriteChunk(stream, "iTXt", Encoding.UTF8.GetBytes($"{name}\0\0\0\0\0{text}"));

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        byte[] body = [.. Encoding.ASCII.GetBytes(type), .. data];
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        stream.Write(number);
        stream.Write(body);
        BinaryPrimitives.WriteUInt32BigEndian(number, Crc(body));
        stream.Write(number);
    }

    // The checksum of PNG chunks (CRC-32, polynomial 0xEDB88320).
    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        var crc = 0xFFFFFFFF;
        foreach (var b in bytes)
        {
            crc = _crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        return ~crc;
    }

    private static uint[] MakeCrcTable()
    {
        var table = new uint[256];
        for (var i = 0u; i < table.Length; i++)
        {
            var value = i;
            for (var bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0 ? 0xEDB88320 ^ (value >> 1) : value >> 1;
            }

            table[i] = value;
        }

        return table;
    }
}
