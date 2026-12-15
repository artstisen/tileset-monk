namespace TilesetMonk.App;

/// <summary>A button of the tileset manager (<see cref="TilesetManagerLayout"/>).</summary>
public enum ManagerButton
{
    /// <summary>Closes the manager.</summary>
    Done,

    /// <summary>Shows the previous tileset at the left.</summary>
    PreviousSet,

    /// <summary>Shows the next tileset at the left.</summary>
    NextSet,

    /// <summary>Takes tiles from the previous tileset at the right.</summary>
    PreviousSource,

    /// <summary>Takes tiles from the next tileset at the right.</summary>
    NextSource,

    /// <summary>Moves the tile selected one place to the left.</summary>
    MoveLeft,

    /// <summary>Moves the tile selected one place to the right.</summary>
    MoveRight,

    /// <summary>Opens the tile selected in the tile editor.</summary>
    Edit,

    /// <summary>Adds an empty tile and opens it in the tile editor.</summary>
    AddEmpty,

    /// <summary>Puts a copy of the tile selected right after it.</summary>
    Duplicate,

    /// <summary>Mirrors the tile selected left to right.</summary>
    FlipHorizontal,

    /// <summary>Mirrors the tile selected top to bottom.</summary>
    FlipVertical,

    /// <summary>Swaps the set and clear pixels of the tile selected.</summary>
    Invert,

    /// <summary>Clears the pixels of the tile selected.</summary>
    Clear,

    /// <summary>Deletes the tile selected.</summary>
    Delete,

    /// <summary>Adds a copy of the tileset shown.</summary>
    CopySet,

    /// <summary>Deletes the tileset shown.</summary>
    DeleteSet,
}
