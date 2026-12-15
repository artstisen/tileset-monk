namespace TilesetMonk;

/// <summary>
/// Applies <see cref="Preprocessing"/> to a picture's samples, in this order: the color changes (<see cref="ColorShift"/>, in
/// OKLab), inverting (each RGB channel), a tone curve on the OKLCH lightness (dark, middle and bright tones lightened or
/// darkened; black and white stay where they are), contrast (the lightness spread from the samples' average), an unsharp mask on the lightness (pushed away from the average of its 3 x 3
/// neighbours), the chroma scaled for the saturation (or none for gray and black and white), and last black and white (each
/// sample black or white, split at the middle lightness). Hues stay as they are, but for inverting and the color changes. A
/// color too saturated for the screen keeps its lightness and hue and loses chroma until it fits.
/// </summary>
public static class Preprocessor
{
    // How far a tone moves at 100: a part of the whole lightness range.
    private const double ToneStrength = 0.2;

    // How strongly the lightness is pushed away from the blurred lightness at 100.
    private const double SharpenStrength = 1.5;

    private const int CurveSteps = 1024;

    // Black and white splits at the middle of the OKLCH lightness (about #777777).
    private const double BlackWhiteSplit = 0.5;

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
                "A tone or the saturation is outside -100 to 100, sharpening outside 0 to 100, or a color change is not valid.");
        }

        if (settings.IsNone)
        {
            return samples.ToArray();
        }

        var colors = new Oklch[samples.Length];
        var lightness = new double[samples.Length];
        var curve = ToneCurve(settings);
        var shifts = settings.Shifts.Select(Prepare).ToArray();
        for (var i = 0; i < samples.Length; i++)
        {
            var color = shifts.Length > 0 ? Shift(samples[i], shifts) : samples[i];
            if (settings.Invert)
            {
                color ^= 0xFFFFFF;
            }

            colors[i] = ColorMath.ToOklch(color);
            lightness[i] = Curve(curve, colors[i].L);
        }

        if (settings.Contrast != 0)
        {
            var middle = lightness.Average();
            var spread = 1 + ((double)settings.Contrast / Preprocessing.MaxTone);
            for (var i = 0; i < lightness.Length; i++)
            {
                lightness[i] = middle + ((lightness[i] - middle) * spread);
            }
        }

        if (settings.Sharpen > 0)
        {
            lightness = Sharpen(lightness, width, height, settings.Sharpen * SharpenStrength / Preprocessing.MaxSharpen);
        }

        var chroma = settings.Mode == ColorMode.Color ? 1 + ((double)settings.Saturation / Preprocessing.MaxTone) : 0;
        var blackWhite = settings.Mode == ColorMode.BlackWhite;
        var result = new uint[samples.Length];
        for (var i = 0; i < samples.Length; i++)
        {
            var l = blackWhite ? (lightness[i] < BlackWhiteSplit ? 0 : 1) : lightness[i];
            result[i] = ColorMath.FromOklch(colors[i] with { L = l, C = colors[i].C * chroma });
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

    // A color change ready to apply: its color and its difference in OKLab, and its radius.
    private readonly record struct PreparedShift(Lab From, Lab Change, double Radius);

    private readonly record struct Lab(double L, double A, double B)
    {
        public static Lab Of(uint color)
        {
            var c = ColorMath.ToOklch(color);
            var hue = c.H * Math.PI / 180;
            return new Lab(c.L, c.C * Math.Cos(hue), c.C * Math.Sin(hue));
        }

        public uint ToColor()
        {
            var hue = Math.Atan2(B, A) * 180 / Math.PI;
            return ColorMath.FromOklch(new Oklch(L, Math.Sqrt((A * A) + (B * B)), hue < 0 ? hue + 360 : hue));
        }

        public double DistanceTo(Lab other)
        {
            var dl = L - other.L;
            var da = A - other.A;
            var db = B - other.B;
            return Math.Sqrt((dl * dl) + (da * da) + (db * db));
        }
    }

    private static PreparedShift Prepare(ColorShift shift)
    {
        var from = Lab.Of(shift.From);
        var to = Lab.Of(shift.To);
        return new PreparedShift(from, new Lab(to.L - from.L, to.A - from.A, to.B - from.B), shift.Radius);
    }

    // Every change moves the color by its difference, weighted from 1 at its color to 0 at its radius (smoothly, so no edge
    // shows); the distances are measured on the color as it was, so the order of the changes does not matter.
    private static uint Shift(uint color, PreparedShift[] shifts)
    {
        var lab = Lab.Of(color);
        double l = lab.L, a = lab.A, b = lab.B;
        var moved = false;
        foreach (var shift in shifts)
        {
            var distance = lab.DistanceTo(shift.From) / shift.Radius;
            if (distance >= 1)
            {
                continue;
            }

            var weight = (1 - (distance * distance)) * (1 - (distance * distance));
            l += weight * shift.Change.L;
            a += weight * shift.Change.A;
            b += weight * shift.Change.B;
            moved = true;
        }

        return moved ? new Lab(l, a, b).ToColor() : color;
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
