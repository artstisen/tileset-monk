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
}
