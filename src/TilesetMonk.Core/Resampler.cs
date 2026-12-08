namespace TilesetMonk;

/// <summary>Scales a picture by averaging the area each target pixel covers (a box filter), so no detail is skipped when shrinking.</summary>
internal static class Resampler
{
    /// <summary>Returns the picture scaled to <paramref name="width"/> x <paramref name="height"/>, as 0xRRGGBB row by row.</summary>
    public static uint[] Box(RgbImage image, int width, int height)
    {
        var columns = Weights(image.Width, width);
        var rows = Weights(image.Height, height);

        // Horizontal pass: every source row shrunk to the target width.
        var source = image.Pixels;
        var wide = new float[image.Height * width * 3];
        for (var sy = 0; sy < image.Height; sy++)
        {
            for (var tx = 0; tx < width; tx++)
            {
                var (start, weights) = columns[tx];
                float r = 0, g = 0, b = 0;
                for (var i = 0; i < weights.Length; i++)
                {
                    var color = source[(sy * image.Width) + start + i];
                    r += weights[i] * ((color >> 16) & 0xFF);
                    g += weights[i] * ((color >> 8) & 0xFF);
                    b += weights[i] * (color & 0xFF);
                }

                var o = ((sy * width) + tx) * 3;
                wide[o] = r;
                wide[o + 1] = g;
                wide[o + 2] = b;
            }
        }

        // Vertical pass.
        var result = new uint[width * height];
        for (var ty = 0; ty < height; ty++)
        {
            var (start, weights) = rows[ty];
            for (var tx = 0; tx < width; tx++)
            {
                float r = 0, g = 0, b = 0;
                for (var i = 0; i < weights.Length; i++)
                {
                    var o = (((start + i) * width) + tx) * 3;
                    r += weights[i] * wide[o];
                    g += weights[i] * wide[o + 1];
                    b += weights[i] * wide[o + 2];
                }

                result[(ty * width) + tx] = ColorMath.Pack(r, g, b);
            }
        }

        return result;
    }

    // For each target pixel: the first source pixel it covers and how much of each covered source pixel counts (summing to 1).
    // When enlarging, a target pixel lies inside one source pixel and takes it whole.
    private static (int Start, float[] Weights)[] Weights(int source, int target)
    {
        var scale = (double)source / target;
        var result = new (int, float[])[target];
        for (var t = 0; t < target; t++)
        {
            var from = t * scale;
            var to = (t + 1) * scale;
            var first = (int)Math.Floor(from);
            var last = Math.Min(source - 1, Math.Max(first, (int)Math.Ceiling(to) - 1));
            var weights = new float[last - first + 1];
            for (var s = first; s <= last; s++)
            {
                var overlap = Math.Min(to, s + 1) - Math.Max(from, s);
                weights[s - first] = (float)(Math.Max(0, overlap) / (to - from));
            }

            result[t] = (first, weights);
        }

        return result;
    }
}
