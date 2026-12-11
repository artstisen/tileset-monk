namespace TilesetMonk;

/// <summary>
/// Changes made to the picture's samples before the palette and the tiles are fitted (see <see cref="Preprocessor"/>): the
/// lightness of the dark, middle and bright tones, the saturation, and sharpening. All zero leaves the samples as they are.
/// </summary>
/// <param name="Dark">Lightens (positive) or darkens (negative) the dark tones, -100 to 100.</param>
/// <param name="Mid">Lightens or darkens the middle tones, -100 to 100.</param>
/// <param name="Bright">Lightens or darkens the bright tones, -100 to 100.</param>
/// <param name="Sharpen">How much the contours are sharpened, 0 to 100.</param>
/// <param name="Saturation">
/// Changes the saturation (OKLCH chroma) by a percentage, -100 to 100: -100 makes gray, 100 doubles it.
/// </param>
public readonly record struct Preprocessing(int Dark = 0, int Mid = 0, int Bright = 0, int Sharpen = 0, int Saturation = 0)
{
    /// <summary>The largest change of a tone, either way.</summary>
    public const int MaxTone = 100;

    /// <summary>The largest amount of sharpening.</summary>
    public const int MaxSharpen = 100;

    /// <summary>True when nothing is changed.</summary>
    public bool IsNone => this == default;

    /// <summary>True when every value is within its range.</summary>
    public bool IsValid =>
        Math.Abs(Dark) <= MaxTone && Math.Abs(Mid) <= MaxTone && Math.Abs(Bright) <= MaxTone && Sharpen is >= 0 and <= MaxSharpen
        && Math.Abs(Saturation) <= MaxTone;
}
