namespace TilesetMonk;

/// <summary>
/// Applies <see cref="Preprocessing"/> to a picture's samples, in OKLCH, so hues stay as they are: a tone curve on the
/// lightness (dark, middle and bright tones lightened or darkened; black and white stay where they are), an unsharp mask on the
/// lightness (pushed away from the average of its 3 x 3 neighbours), and the chroma scaled for the saturation. A color too
/// saturated for the screen keeps its lightness and hue and loses chroma until it fits.
/// </summary>
public static class Preprocessor
{
    // How far a tone moves at 100: a part of the whole lightness range.
    private const double ToneStrength = 0.2;

    // How strongly the lightness is pushed away from the blurred lightness at 100.
    private const double SharpenStrength = 1.5;

    private const int CurveSteps = 1024;

    /// <summary>Returns the samples changed by <paramref name="settings"/>; a copy when there is nothing to change.</summary>
    /// <param name="samples">The samples as 0xRRGGBB, row by row.</param>
    /// <param name="width">The width of the samples.</param>
    /// <param name="height">The height of the samples.</param>
    /// <param name="settings">The changes.</param>
    /// <returns>The changed samples, row by row.</returns>
    public static uint[] Apply(ReadOnlySpan<uint> samples, int width, int height, Preprocessing settings)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfNotEqual(samples.Length, width * height, nameof(samples));
        if (!settings.IsValid)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings,
                "A tone or the saturation is outside -100 to 100, or sharpening outside 0 to 100.");
        }

        if (settings.IsNone)
        {
            return samples.ToArray();
        }

        var colors = new Oklch[samples.Length];
        var lightness = new double[samples.Length];
        var curve = ToneCurve(settings);
        for (var i = 0; i < samples.Length; i++)
        {
            colors[i] = ColorMath.ToOklch(samples[i]);
            lightness[i] = Curve(curve, colors[i].L);
        }

        if (settings.Sharpen > 0)
        {
            lightness = Sharpen(lightness, width, height, settings.Sharpen * SharpenStrength / Preprocessing.MaxSharpen);
        }

        var chroma = 1 + ((double)settings.Saturation / Preprocessing.MaxTone);
        var result = new uint[samples.Length];
        for (var i = 0; i < samples.Length; i++)
        {
            result[i] = ColorMath.FromOklch(colors[i] with { L = lightness[i], C = colors[i].C * chroma });
        }

        return result;
    }

    /// <summary>The lightness a tone curve gives for a lightness, both 0 to 1.</summary>
    /// <param name="lightness">The lightness before.</param>
    /// <param name="settings">The tones to change; sharpening is not used.</param>
    /// <returns>The lightness after.</returns>
    public static double Tone(double lightness, Preprocessing settings) => Curve(ToneCurve(settings), lightness);

    // The curve as a table, made never to go down (two strong changes the opposite way could otherwise fold it), so a lighter
    // sample never ends darker than a darker one.
    private static double[] ToneCurve(Preprocessing settings)
    {
        var curve = new double[CurveSteps + 1];
        var highest = 0.0;
        for (var i = 0; i <= CurveSteps; i++)
        {
            var l = (double)i / CurveSteps;
            var d = 1 - l;

            // Each weight is 1 where its tones are (a third, a half, two thirds) and 0 at black and white.
            var dark = 6.75 * l * d * d;
            var mid = 4 * l * d;
            var bright = 6.75 * l * l * d;
            var change = ((settings.Dark * dark) + (settings.Mid * mid) + (settings.Bright * bright)) * ToneStrength / Preprocessing.MaxTone;
            highest = Math.Max(highest, Math.Clamp(l + change, 0, 1));
            curve[i] = highest;
        }

        return curve;
    }

    private static double Curve(double[] curve, double lightness)
    {
        var position = Math.Clamp(lightness, 0, 1) * CurveSteps;
        var index = Math.Min((int)position, CurveSteps - 1);
        var part = position - index;
        return (curve[index] * (1 - part)) + (curve[index + 1] * part);
    }

    private static double[] Sharpen(double[] lightness, int width, int height, double amount)
    {
        var result = new double[lightness.Length];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                // A 1-2-1 blur both ways; samples beyond the edge repeat the edge.
                double blurred = 0;
                for (var dy = -1; dy <= 1; dy++)
                {
                    var sy = Math.Clamp(y + dy, 0, height - 1);
                    var wy = dy == 0 ? 2 : 1;
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var sx = Math.Clamp(x + dx, 0, width - 1);
                        var wx = dx == 0 ? 2 : 1;
                        blurred += lightness[(sy * width) + sx] * wx * wy;
                    }
                }

                var here = lightness[(y * width) + x];
                result[(y * width) + x] = here + (amount * (here - (blurred / 16)));
            }
        }

        return result;
    }
}
