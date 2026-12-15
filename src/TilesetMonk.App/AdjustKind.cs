namespace TilesetMonk.App;

/// <summary>What the sidebar's palette buttons change.</summary>
public enum AdjustKind
{
    /// <summary>Saturation of every color, in percent.</summary>
    Saturation,

    /// <summary>Hue of every color, in degrees.</summary>
    Hue,

    /// <summary>Lightness of every color, in points.</summary>
    Lightness,

    /// <summary>Brightness of the palette, in percent: middle tones lighter or darker, black and white kept.</summary>
    Brightness,

    /// <summary>Contrast of the palette, in percent: lightness spread from or drawn to the palette's average.</summary>
    Contrast,
}
