using System.Numerics;

namespace TilesetMonk;

/// <summary>
/// Makes a tileset for one picture: the tile shapes that, together, let the converter reproduce the picture's samples best.
/// Every cell's samples split into darker and lighter ones give the shape that cell would fit best; the most common
/// high-contrast shapes start the tileset, and then, a number of rounds, every cell is fitted as <see cref="TileConverter"/> does
/// and every tile takes the shape most of its cells want (k-means on shapes). Tiles closer than the variety to another tile, and
/// tiles no cell uses, are replaced by the shape of the cell fitted worst. A tile and its inverse count as one shape (the colors
/// swap), and an empty tile is always the first. The result depends only on the input.
/// </summary>
public static class TileGenerator
{
    /// <summary>The fewest tiles to generate.</summary>
    public const int MinCount = 2;

    /// <summary>The largest variety: tiles at least this many pixels apart.</summary>
    public const int MaxVariety = 6;

    /// <summary>The most pixels a generated tile can have.</summary>
    public const int MaxPixels = 64;

    private const int Rounds = 12;

    // Cells with less lightness difference than this (OKLCH, 0 to 1) are flat: an empty tile fits them.
    private const double FlatContrast = 0.02;

    // A pixel with no 4-neighbour of the same value in its tile is kept only when its cells want it this much more than the
    // average pixel, so tiles stay shapes rather than scattered pixels.
    private const double IsolatedPenalty = 0.5;

    /// <summary>Generates a tileset for a picture's samples.</summary>
    /// <param name="samples">The samples, as <see cref="TileConverter.Samples"/> makes them: whole cells of tile size.</param>
    /// <param name="tileWidth">The tile width in pixels.</param>
    /// <param name="tileHeight">The tile height in pixels.</param>
    /// <param name="palette">The palette the picture is converted with.</param>
    /// <param name="count">How many tiles to make (fewer when the picture has fewer different shapes).</param>
    /// <param name="variety">How many pixels every two tiles differ by at least, 1 to <see cref="MaxVariety"/>.</param>
    /// <returns>The tileset: an empty tile, then the others, the most used first.</returns>
    public static Tileset Generate(RgbImage samples, int tileWidth, int tileHeight, Palette palette, int count, int variety)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(palette);
        ArgumentOutOfRangeException.ThrowIfLessThan(tileWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(tileHeight, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tileWidth * tileHeight, MaxPixels, nameof(tileWidth));
        ArgumentOutOfRangeException.ThrowIfLessThan(count, MinCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, Tileset.MaxTiles);
        ArgumentOutOfRangeException.ThrowIfLessThan(variety, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(variety, MaxVariety);
        if (samples.Width % tileWidth != 0 || samples.Height % tileHeight != 0)
        {
            throw new ArgumentException($"The samples are not whole cells of {tileWidth}x{tileHeight}.", nameof(samples));
        }

        var shapes = new Shapes(tileWidth, tileHeight);
        var cells = CellsOf(samples, tileWidth, tileHeight);
        var tiles = StartingTiles(cells, shapes, count, variety);
        var assigned = new (TileCell Cell, long Error)[cells.Length];
        for (var round = 0; round < Rounds; round++)
        {
            Assign(cells, tiles, shapes, palette, assigned);
            if (!Improve(cells, tiles, shapes, palette, assigned, variety))
            {
                break;
            }
        }

        Assign(cells, tiles, shapes, palette, assigned);
        return ToTileset(tiles, shapes, assigned);
    }

    private static uint[][] CellsOf(RgbImage samples, int tileWidth, int tileHeight)
    {
        var columns = samples.Width / tileWidth;
        var rows = samples.Height / tileHeight;
        var pixels = samples.Pixels;
        var cells = new uint[columns * rows][];
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var cell = new uint[tileWidth * tileHeight];
                for (var y = 0; y < tileHeight; y++)
                {
                    for (var x = 0; x < tileWidth; x++)
                    {
                        cell[(y * tileWidth) + x] = pixels[(((row * tileHeight) + y) * samples.Width) + (column * tileWidth) + x];
                    }
                }

                cells[(row * columns) + column] = cell;
            }
        }

        return cells;
    }

    // The empty tile, then the most common cell shapes (weighted by their contrast), each far enough from those taken.
    private static List<ulong> StartingTiles(uint[][] cells, Shapes shapes, int count, int variety)
    {
        Dictionary<ulong, double> weights = [];
        foreach (var cell in cells)
        {
            var (shape, contrast) = Split(cell, shapes);
            if (shape != 0)
            {
                weights[shape] = weights.GetValueOrDefault(shape) + contrast;
            }
        }

        List<ulong> tiles = [0];
        foreach (var shape in weights.OrderByDescending(w => w.Value).ThenBy(w => w.Key).Select(w => w.Key))
        {
            if (tiles.Count == count)
            {
                break;
            }

            if (tiles.TrueForAll(tile => shapes.Distance(tile, shape) >= variety))
            {
                tiles.Add(shape);
            }
        }

        return tiles;
    }

    // The cell's shape: the samples darker than the cell's average lightness are set. Flat cells give 0.
    private static (ulong Shape, double Contrast) Split(uint[] cell, Shapes shapes)
    {
        Span<double> lightness = stackalloc double[cell.Length];
        var mean = 0.0;
        for (var i = 0; i < cell.Length; i++)
        {
            lightness[i] = ColorMath.ToOklch(cell[i]).L;
            mean += lightness[i];
        }

        mean /= cell.Length;
        ulong shape = 0;
        double dark = 0, light = 0;
        int darkCount = 0, lightCount = 0;
        for (var i = 0; i < cell.Length; i++)
        {
            if (lightness[i] < mean)
            {
                shape |= 1UL << i;
                dark += lightness[i];
                darkCount++;
            }
            else
            {
                light += lightness[i];
                lightCount++;
            }
        }

        if (darkCount == 0 || lightCount == 0)
        {
            return (0, 0);
        }

        var contrast = (light / lightCount) - (dark / darkCount);
        return contrast < FlatContrast ? (0, 0) : (shapes.Canonical(shape), contrast);
    }

    private static void Assign(uint[][] cells, List<ulong> tiles, Shapes shapes, Palette palette, (TileCell Cell, long Error)[] assigned)
    {
        var masks = tiles.Select(shapes.ToMask).ToArray();
        Parallel.For(0, cells.Length, i => assigned[i] = TileConverter.FitCell(cells[i], masks, palette));
    }

    // Gives every tile but the empty one the shape its cells want, then replaces tiles that are unused or too close to another.
    // Returns false when nothing changed.
    private static bool Improve(uint[][] cells, List<ulong> tiles, Shapes shapes, Palette palette, (TileCell Cell, long Error)[] assigned, int variety)
    {
        var pixels = shapes.Pixels;
        var votes = new double[tiles.Count, pixels];
        var used = new bool[tiles.Count];
        for (var c = 0; c < cells.Length; c++)
        {
            var (cell, _) = assigned[c];
            var fg = palette[cell.Foreground];
            var bg = palette[cell.Background];
            used[cell.Tile] = true;
            if (fg == bg)
            {
                continue;
            }

            // Positive: the sample is nearer the foreground, so it wants its pixel set.
            for (var p = 0; p < pixels; p++)
            {
                votes[cell.Tile, p] += ColorMath.Distance(cells[c][p], bg) - ColorMath.Distance(cells[c][p], fg);
            }
        }

        var changed = false;
        for (var t = 1; t < tiles.Count; t++)
        {
            var shape = used[t] ? shapes.Canonical(Vote(votes, t, shapes)) : 0;
            if (shape != tiles[t])
            {
                tiles[t] = shape;
                changed = true;
            }
        }

        // Tiles that became empty, unused or too close to an earlier one get the shape of the cells fitted worst.
        var worst = Enumerable.Range(0, cells.Length).OrderByDescending(c => assigned[c].Error).ThenBy(c => c).ToList();
        var next = 0;
        for (var t = 1; t < tiles.Count; t++)
        {
            if (tiles[t] != 0 && Enumerable.Range(0, t).All(other => shapes.Distance(tiles[other], tiles[t]) >= variety))
            {
                continue;
            }

            tiles[t] = 0;
            changed = true;
            for (; next < worst.Count; next++)
            {
                var (shape, _) = Split(cells[worst[next]], shapes);
                if (shape != 0 && tiles.TrueForAll(tile => shapes.Distance(tile, shape) >= variety))
                {
                    tiles[t] = shape;
                    next++;
                    break;
                }
            }
        }

        // A tile left without a shape is dropped (the picture has fewer different shapes than asked for).
        for (var t = tiles.Count - 1; t >= 1; t--)
        {
            if (tiles[t] == 0)
            {
                tiles.RemoveAt(t);
            }
        }

        return changed;
    }

    private static ulong Vote(double[,] votes, int tile, Shapes shapes)
    {
        var pixels = shapes.Pixels;
        ulong shape = 0;
        var total = 0.0;
        for (var p = 0; p < pixels; p++)
        {
            total += Math.Abs(votes[tile, p]);
            if (votes[tile, p] > 0)
            {
                shape |= 1UL << p;
            }
        }

        // A lone pixel flips to its neighbours' value unless its cells want it clearly more than the average pixel.
        var result = shape;
        for (var p = 0; p < pixels; p++)
        {
            if (shapes.IsIsolated(shape, p) && Math.Abs(votes[tile, p]) < IsolatedPenalty * total / pixels)
            {
                result ^= 1UL << p;
            }
        }

        return result;
    }

    private static Tileset ToTileset(List<ulong> tiles, Shapes shapes, (TileCell Cell, long Error)[] assigned)
    {
        var uses = new int[tiles.Count];
        foreach (var (cell, _) in assigned)
        {
            uses[cell.Tile]++;
        }

        var order = Enumerable.Range(1, tiles.Count - 1).OrderByDescending(t => uses[t]).ThenBy(t => tiles[t]);
        List<Tile> result = [new Tile("empty", shapes.ToMask(0))];
        var number = 1;
        foreach (var t in order)
        {
            result.Add(new Tile($"g{number++}", shapes.ToMask(tiles[t])));
        }

        return new Tileset(result);
    }

    // Tile shapes as bits, pixel i at bit i, row by row.
    private sealed class Shapes(int width, int height)
    {
        public int Pixels { get; } = width * height;

        private ulong All => Pixels == 64 ? ulong.MaxValue : (1UL << Pixels) - 1;

        // Of a shape and its inverse, the one with fewer set pixels (on a tie, the smaller number): both give the same cells.
        public ulong Canonical(ulong shape)
        {
            var inverse = ~shape & All;
            var set = BitOperations.PopCount(shape);
            var inverseSet = BitOperations.PopCount(inverse);
            return set < inverseSet || (set == inverseSet && shape < inverse) ? shape : inverse;
        }

        // How many pixels two shapes differ by, counting a shape and its inverse as one.
        public int Distance(ulong a, ulong b)
        {
            var differ = BitOperations.PopCount(a ^ b);
            return Math.Min(differ, Pixels - differ);
        }

        public bool IsIsolated(ulong shape, int pixel)
        {
            var x = pixel % width;
            var y = pixel / width;
            var value = (shape >> pixel) & 1;
            return Neighbour(x - 1, y) != value && Neighbour(x + 1, y) != value && Neighbour(x, y - 1) != value && Neighbour(x, y + 1) != value;

            // Outside the tile counts as different, so an edge pixel needs a neighbour inside to be kept.
            ulong Neighbour(int nx, int ny) =>
                nx < 0 || ny < 0 || nx >= width || ny >= height ? 2 : (shape >> ((ny * width) + nx)) & 1;
        }

        public TileMask ToMask(ulong shape)
        {
            var pixels = new bool[Pixels];
            for (var i = 0; i < Pixels; i++)
            {
                pixels[i] = ((shape >> i) & 1) != 0;
            }

            return new TileMask(width, height, pixels);
        }
    }
}
