namespace TilesetMonk.App;

/// <summary>
/// Changes made to a whole palette (<see cref="Session.AdjustPaletteFrom"/>): saturation in percent, hue in degrees, lightness
/// in points, and brightness and contrast in percent (<see cref="ColorMath.AdjustTone"/>). All 0 changes nothing.
/// </summary>
public readonly record struct PaletteChange(
    double Saturation = 0,
    double Hue = 0,
    double Lightness = 0,
    double Brightness = 0,
    double Contrast = 0)
{
    /// <summary>True when any change is not 0.</summary>
    public bool IsAny => this != default;
}
