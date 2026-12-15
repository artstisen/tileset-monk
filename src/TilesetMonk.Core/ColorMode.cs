namespace TilesetMonk;

/// <summary>Whether preprocessing keeps the picture's colors, makes it gray, or makes it black and white.</summary>
public enum ColorMode
{
    /// <summary>The colors are kept (the saturation setting applies).</summary>
    Color,

    /// <summary>Every sample loses its saturation.</summary>
    Gray,

    /// <summary>Every sample becomes black or white, split at the middle lightness, after all other steps.</summary>
    BlackWhite,
}
