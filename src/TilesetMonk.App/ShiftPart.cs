namespace TilesetMonk.App;

/// <summary>Which part of a row in the Pre tab's list of color changes is under a cell.</summary>
public enum ShiftPart
{
    /// <summary>The row: selects the change, for Range.</summary>
    Select,

    /// <summary>The swatch of the new color: opens the color editor for it.</summary>
    Edit,

    /// <summary>The x button: removes the change.</summary>
    Remove,
}
