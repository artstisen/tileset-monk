namespace TilesetMonk;

/// <summary>
/// Reads tiles drawn as small pictures (one picture per tile, as big as the tile): dark opaque pixels are set,
/// light or transparent pixels are clear.
/// </summary>
public static class TileImages
{
    /// <summary>Reads one tile picture.</summary>
    /// <param name="path">The picture file.</param>
    /// <returns>The mask.</returns>
    /// <exception cref="InvalidDataException">The file is not a picture, or is larger than <see cref="TileMask.MaxSize"/>.</exception>
    public static TileMask ReadMask(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        using var stream = File.OpenRead(path);
        return ReadMask(stream);
    }

    /// <summary>Reads one tile picture from a stream.</summary>
    /// <param name="stream">The encoded picture.</param>
    /// <returns>The mask.</returns>
    /// <exception cref="InvalidDataException">The data is not a picture, or is larger than <see cref="TileMask.MaxSize"/>.</exception>
    public static TileMask ReadMask(Stream stream)
    {
        using var bitmap = ImageFile.DecodeRgba(stream);
        if (bitmap.Width > TileMask.MaxSize || bitmap.Height > TileMask.MaxSize)
        {
            throw new InvalidDataException(
                $"A tile picture is {bitmap.Width}x{bitmap.Height}; at most {TileMask.MaxSize}x{TileMask.MaxSize} is allowed.");
        }

        var source = bitmap.GetPixelSpan();
        var pixels = new bool[bitmap.Width * bitmap.Height];
        for (var i = 0; i < pixels.Length; i++)
        {
            var o = i * 4;
            var luminance = (source[o] * 299) + (source[o + 1] * 587) + (source[o + 2] * 114);
            pixels[i] = source[o + 3] >= 128 && luminance < 128 * 1000;
        }

        return new TileMask(bitmap.Width, bitmap.Height, pixels);
    }

    /// <summary>Reads tile pictures into a tileset, in the order given; each tile is named after its file.</summary>
    /// <param name="paths">The picture files.</param>
    /// <returns>The tileset.</returns>
    public static Tileset ReadTileset(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return new Tileset(paths.Select(path => new Tile(Path.GetFileNameWithoutExtension(path), ReadMask(path))));
    }

    /// <summary>Reads every PNG file in a folder into a tileset, ordered by file name (ordinal, so the order is the same on every system).</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="searchPattern">Which files to take, such as <c>tile-*.png</c>.</param>
    /// <returns>The tileset.</returns>
    public static Tileset ReadFolder(string folder, string searchPattern = "*.png")
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        ArgumentException.ThrowIfNullOrEmpty(searchPattern);
        // Case-insensitive on every system, so *.png also finds TILE1.PNG on Linux.
        var files = Directory.GetFiles(folder, searchPattern, new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive });
        return ReadTileset(files.Order(StringComparer.Ordinal));
    }
}
