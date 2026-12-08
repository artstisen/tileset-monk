namespace TilesetMonk.App;

/// <summary>What the brush changes when painting.</summary>
public enum BrushMode
{
    /// <summary>Tile and both colors.</summary>
    All,

    /// <summary>Only the tile; the cell keeps its colors.</summary>
    Tile,

    /// <summary>Only the colors; the cell keeps its tile.</summary>
    Colors,
}
