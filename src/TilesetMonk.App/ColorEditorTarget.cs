namespace TilesetMonk.App;

/// <summary>What the color editor changes when its color is used.</summary>
public enum ColorEditorTarget
{
    /// <summary>A palette color (<see cref="ColorEditor.Index"/>), everywhere it is used.</summary>
    PaletteColor,

    /// <summary>The outline color.</summary>
    Outline,

    /// <summary>The canvas color: the empty cells in the color most empty cells show (<see cref="Session.CanvasColor"/>).</summary>
    Canvas,

    /// <summary>A color of the picture, in the Pre tab: the new color of a color change made before converting.</summary>
    PictureColor,
}
