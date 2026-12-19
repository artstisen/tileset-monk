namespace TilesetMonk.App;

/// <summary>Which tab of the panel is shown.</summary>
public enum PanelTab
{
    /// <summary>Tiles, palettes, brush, outline, grid and canvas; the view shows the drawing.</summary>
    Tiles,

    /// <summary>The preprocessing of the picture; the view shows the samples the tiles are fitted to.</summary>
    Pre,

    /// <summary>Drawing pixels over the tiles; the view shows the drawing.</summary>
    Pixel,

    /// <summary>The frame that crops exports; the view shows the drawing with it.</summary>
    Out,
}
