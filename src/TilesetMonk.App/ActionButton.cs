namespace TilesetMonk.App;

/// <summary>A button of the row above the message line: each writes a command on the command line (Help opens the help).</summary>
public enum ActionButton
{
    /// <summary>Writes an <c>open</c> command.</summary>
    Open,

    /// <summary>Writes a <c>save</c> command with a file name.</summary>
    Save,

    /// <summary>Writes an <c>export</c> command to a <c>.png</c> file.</summary>
    ExportPng,

    /// <summary>Writes an <c>export</c> command to an <c>.svg</c> file.</summary>
    ExportSvg,

    /// <summary>Writes a <c>colors from</c> command.</summary>
    ColorsFrom,

    /// <summary>Opens the help, as F1 does.</summary>
    Help,

    /// <summary>Starts again with an empty drawing, as at start (asks first when unsaved changes would be lost).</summary>
    Clear,

    /// <summary>Writes a <c>stamp</c> command; in the Pixel tab, not in the button row.</summary>
    Stamp,

    /// <summary>Writes an <c>out</c> command to a <c>.png</c> file; in the Out tab.</summary>
    OutPng,

    /// <summary>Writes an <c>out</c> command to an <c>.svg</c> file; in the Out tab.</summary>
    OutSvg,
}
