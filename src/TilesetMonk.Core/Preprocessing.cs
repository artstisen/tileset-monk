using System.Collections.Immutable;

namespace TilesetMonk;

/// <summary>
/// Changes made to the picture's samples before the palette and the tiles are fitted (see <see cref="Preprocessor"/>): color
/// changes, inverting, the lightness of the dark, middle and bright tones, contrast, sharpening, the saturation, and gray or black and
/// white. The default leaves the samples as they are.
/// </summary>
/// <param name="Dark">Lightens (positive) or darkens (negative) the dark tones, -100 to 100.</param>
/// <param name="Mid">Lightens or darkens the middle tones, -100 to 100; in black and white, it moves where black and white split.</param>
/// <param name="Bright">Lightens or darkens the bright tones, -100 to 100.</param>
/// <param name="Sharpen">How much the contours are sharpened, 0 to 100.</param>
/// <param name="Saturation">
/// Changes the saturation (OKLCH chroma) by a percentage, -100 to 100: -100 makes gray, 100 doubles it.
/// </param>
/// <param name="Invert">True to make a negative: every color becomes its opposite (white for black, orange for blue).</param>
/// <param name="Mode">Colors, gray or black and white.</param>
/// <param name="Contrast">
/// Spreads the lightness from the samples' average (positive) or draws it to it (negative), -100 to 100: 100 doubles the
/// distance, -100 makes every sample the average lightness.
/// </param>
public readonly record struct Preprocessing(
    int Dark = 0,
    int Mid = 0,
    int Bright = 0,
    int Sharpen = 0,
    int Saturation = 0,
    bool Invert = false,
    ColorMode Mode = ColorMode.Color,
    int Contrast = 0)
{
    /// <summary>The largest change of a tone, either way.</summary>
    public const int MaxTone = 100;

    /// <summary>The largest amount of sharpening.</summary>
    public const int MaxSharpen = 100;

    /// <summary>The most color changes.</summary>
    public const int MaxShifts = 8;

    /// <summary>What <see cref="IsValid"/> checks, said for a message.</summary>
    public const string Limits =
        "Dark, Mid, Bright, Contrast and saturation are -100 to 100, sharpening 0 to 100, the mode color, gray or bw, and there are "
        + "at most 8 color changes, with a range of 1 to 100.";

    /// <summary>The color changes, applied first, to the picture's own colors; empty by default.</summary>
    public ImmutableArray<ColorShift> Shifts
    {
        get => field.IsDefault ? [] : field;
        init;
    }

    /// <summary>True when nothing is changed.</summary>
    public bool IsNone => Equals(default);

    /// <summary>True when every value is within its range.</summary>
    public bool IsValid =>
        IsTone(Dark) && IsTone(Mid) && IsTone(Bright) && Sharpen is >= 0 and <= MaxSharpen
        && IsTone(Saturation) && IsTone(Contrast) && Enum.IsDefined(Mode) && Shifts.Length <= MaxShifts && Shifts.All(shift => shift.IsValid);

    // A range check, not Math.Abs, which throws for int.MinValue.
    private static bool IsTone(int value) => value is >= -MaxTone and <= MaxTone;

    /// <summary>True when both change the samples the same way, color changes included.</summary>
    public bool Equals(Preprocessing other) =>
        Dark == other.Dark && Mid == other.Mid && Bright == other.Bright && Sharpen == other.Sharpen && Saturation == other.Saturation
        && Invert == other.Invert && Mode == other.Mode && Contrast == other.Contrast && Shifts.SequenceEqual(other.Shifts);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Dark);
        hash.Add(Mid);
        hash.Add(Bright);
        hash.Add(Sharpen);
        hash.Add(Saturation);
        hash.Add(Invert);
        hash.Add(Mode);
        hash.Add(Contrast);
        foreach (var shift in Shifts)
        {
            hash.Add(shift);
        }

        return hash.ToHashCode();
    }
}
