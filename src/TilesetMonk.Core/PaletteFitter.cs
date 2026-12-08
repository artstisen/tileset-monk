namespace TilesetMonk;

/// <summary>
/// Picks a small palette that represents the colors of a picture: median cut for a start, then a few rounds of k-means.
/// Deterministic: the same colors always give the same palette.
/// </summary>
public static class PaletteFitter
{
    private const int KMeansRounds = 8;

    /// <summary>Picks at most <paramref name="maxColors"/> colors for <paramref name="colors"/>.</summary>
    /// <param name="colors">The colors to represent, as 0xRRGGBB (one per pixel, so common colors weigh more).</param>
    /// <param name="maxColors">The palette size, 1 to <see cref="Palette.MaxColors"/>.</param>
    /// <returns>The palette, darkest color first; smaller than <paramref name="maxColors"/> when the picture has fewer colors.</returns>
    public static Palette Fit(ReadOnlySpan<uint> colors, int maxColors)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxColors, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxColors, Palette.MaxColors);
        if (colors.IsEmpty)
        {
            throw new ArgumentException("At least one color is required.", nameof(colors));
        }

        var buckets = Histogram(colors);
        uint[] centers = buckets.Length <= maxColors
            ? [.. buckets.Select(b => b.Color)]
            : MedianCut(buckets, maxColors);
        if (buckets.Length > maxColors)
        {
            Refine(buckets, centers);
        }

        return new Palette(centers.Distinct().OrderBy(ColorMath.Luminance).ThenBy(c => c));
    }

    // Colors that differ only in the lowest 3 bits of each channel share a bucket; the bucket keeps their exact average.
    // This turns hundreds of thousands of pixels into at most 32,768 weighted colors.
    private static Bucket[] Histogram(ReadOnlySpan<uint> colors)
    {
        var sums = new long[32768 * 3];
        var counts = new int[32768];
        foreach (var color in colors)
        {
            var r = (int)((color >> 16) & 0xFF);
            var g = (int)((color >> 8) & 0xFF);
            var b = (int)(color & 0xFF);
            var key = ((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3);
            sums[key * 3] += r;
            sums[(key * 3) + 1] += g;
            sums[(key * 3) + 2] += b;
            counts[key]++;
        }

        var buckets = new List<Bucket>();
        for (var key = 0; key < counts.Length; key++)
        {
            var n = counts[key];
            if (n > 0)
            {
                buckets.Add(new Bucket((double)sums[key * 3] / n, (double)sums[(key * 3) + 1] / n, (double)sums[(key * 3) + 2] / n, n));
            }
        }

        return [.. buckets];
    }

    private static uint[] MedianCut(Bucket[] buckets, int maxColors)
    {
        List<(int Start, int End)> boxes = [(0, buckets.Length)];
        while (boxes.Count < maxColors)
        {
            var best = -1;
            var bestScore = 0.0;
            var bestChannel = 0;
            for (var i = 0; i < boxes.Count; i++)
            {
                var (start, end) = boxes[i];
                if (end - start < 2)
                {
                    continue;
                }

                var (channel, range, weight) = Measure(buckets.AsSpan(start, end - start));
                var score = range * weight;
                if (score > bestScore)
                {
                    best = i;
                    bestScore = score;
                    bestChannel = channel;
                }
            }

            if (best < 0)
            {
                break;
            }

            var box = boxes[best];
            var span = buckets.AsSpan(box.Start, box.End - box.Start);
            var c = bestChannel;
            span.Sort((x, y) => x.Channel(c).CompareTo(y.Channel(c)));
            var split = WeightedMedian(span);
            boxes[best] = (box.Start, box.Start + split);
            boxes.Add((box.Start + split, box.End));
        }

        return [.. boxes.Select(box => Mean(buckets.AsSpan(box.Start, box.End - box.Start)))];
    }

    private static (int Channel, double Range, long Weight) Measure(ReadOnlySpan<Bucket> span)
    {
        Span<double> min = [255, 255, 255];
        Span<double> max = [0, 0, 0];
        long weight = 0;
        foreach (var bucket in span)
        {
            for (var c = 0; c < 3; c++)
            {
                min[c] = Math.Min(min[c], bucket.Channel(c));
                max[c] = Math.Max(max[c], bucket.Channel(c));
            }

            weight += bucket.Weight;
        }

        // Green counts most and blue least, as in ColorMath.Distance.
        Span<double> ranges = [(max[0] - min[0]) * 2, (max[1] - min[1]) * 4, (max[2] - min[2]) * 3];
        var channel = ranges[1] >= ranges[0] ? (ranges[1] >= ranges[2] ? 1 : 2) : (ranges[0] >= ranges[2] ? 0 : 2);
        return (channel, ranges[channel], weight);
    }

    // The split index where half the weight lies on each side; both sides keep at least one bucket.
    private static int WeightedMedian(ReadOnlySpan<Bucket> span)
    {
        long total = 0;
        foreach (var bucket in span)
        {
            total += bucket.Weight;
        }

        long running = 0;
        for (var i = 0; i < span.Length - 1; i++)
        {
            running += span[i].Weight;
            if (running * 2 >= total)
            {
                return i + 1;
            }
        }

        return span.Length - 1;
    }

    private static void Refine(Bucket[] buckets, uint[] centers)
    {
        var sums = new double[centers.Length * 3];
        var weights = new long[centers.Length];
        var palette = new Palette(centers);
        for (var round = 0; round < KMeansRounds; round++)
        {
            Array.Clear(sums);
            Array.Clear(weights);
            foreach (var bucket in buckets)
            {
                var color = bucket.Color;
                var nearest = palette.Nearest(color);
                sums[nearest * 3] += bucket.R * bucket.Weight;
                sums[(nearest * 3) + 1] += bucket.G * bucket.Weight;
                sums[(nearest * 3) + 2] += bucket.B * bucket.Weight;
                weights[nearest] += bucket.Weight;
            }

            // A center that won no colors keeps its place.
            for (var i = 0; i < centers.Length; i++)
            {
                if (weights[i] > 0)
                {
                    centers[i] = ColorMath.Pack(sums[i * 3] / weights[i], sums[(i * 3) + 1] / weights[i], sums[(i * 3) + 2] / weights[i]);
                }
            }

            palette = new Palette(centers);
        }
    }

    private static uint Mean(ReadOnlySpan<Bucket> span)
    {
        double r = 0, g = 0, b = 0;
        long weight = 0;
        foreach (var bucket in span)
        {
            r += bucket.R * bucket.Weight;
            g += bucket.G * bucket.Weight;
            b += bucket.B * bucket.Weight;
            weight += bucket.Weight;
        }

        return ColorMath.Pack(r / weight, g / weight, b / weight);
    }

    private readonly record struct Bucket(double R, double G, double B, int Weight)
    {
        public uint Color => ColorMath.Pack(R, G, B);

        public double Channel(int channel) => channel switch
        {
            0 => R,
            1 => G,
            _ => B,
        };
    }
}
