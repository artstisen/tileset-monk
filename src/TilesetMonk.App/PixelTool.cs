namespace TilesetMonk.App;

/// <summary>What the left mouse button does in the Pixel tab.</summary>
public enum PixelTool
{
    /// <summary>Draws pixels in the pixel color.</summary>
    Pencil,

    /// <summary>Makes pixels transparent, so the tile shows again.</summary>
    Erase,

    /// <summary>Gives the area around the pointer the pixel color, up to the pixels drawn.</summary>
    Fill,

    /// <summary>Takes the color under the pointer as the pixel color, and goes back to the pencil.</summary>
    Pick,
}
