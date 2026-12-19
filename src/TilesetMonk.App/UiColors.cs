using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>
/// The app's own colors. The canvas palette holds the document's colors at 0 to <see cref="Session.MaxColors"/> - 1 and these
/// at the top, so the interface keeps its colors whatever picture is open.
/// </summary>
internal static class UiColors
{
    public const int First = Session.MaxColors;

    /// <summary>The place of <see cref="Void"/> among <see cref="Values"/>: the canvas's default background.</summary>
    public const int VoidOffset = 8;

    /// <summary>The place of <see cref="Accent"/> among <see cref="Values"/>.</summary>
    public const int AccentOffset = 2;

    // A span over constant data: callers can read the colors but not change them for everyone else.
    public static ReadOnlySpan<uint> Values =>
    [
        0x1A1A1E, // panel background
        0xC8C8C8, // text
        0xF0C050, // accent
        0x707078, // dim text
        0x2C4A78, // bar background
        0xFFFFFF, // white
        0x000000, // black
        0xE05050, // error
        0x34343C, // outside the document
        0x3A3A42, // editor clear pixel
        0xE8E8E8, // editor set pixel
    ];

    public static CellColor Panel => Color(0);

    public static CellColor Text => Color(1);

    public static CellColor Accent => Color(AccentOffset);

    public static CellColor Dim => Color(3);

    private static CellColor Bar => Color(4);

    public static CellColor White => Color(5);

    public static CellColor Black => Color(6);

    public static CellColor Error => Color(7);

    public static CellColor Void => Color(VoidOffset);

    public static CellColor PixelClear => Color(9);

    public static CellColor PixelSet => Color(10);

    /// <summary>The outline of the tiles: the slot after the fixed colors, set from the document (<see cref="CanvasMapping.PaletteFor"/>).</summary>
    public static CellColor Outline => Color(OutlineOffset);

    public static int OutlineOffset => Values.Length;

    public static CellStyle Normal => new(Text, Panel);

    /// <summary>A heading in the panel or an editor, and lines around one.</summary>
    public static CellStyle Heading => new(Accent, Panel);

    /// <summary>A hint, and text that matters less than the rest.</summary>
    public static CellStyle Hint => new(Dim, Panel);

    /// <summary>A button in the panel.</summary>
    public static CellStyle Button => new(White, Bar);

    /// <summary>A button that is on or chosen (a tab shown, Random on, a mode set), and the main action of a section.</summary>
    public static CellStyle ButtonActive => new(Black, Accent);

    /// <summary>A button that does nothing now (Reset with nothing to reset, Process without a picture).</summary>
    public static CellStyle ButtonDim => new(Dim, Bar);

    private static CellColor Color(int offset) => CellColor.FromIndex((byte)(First + offset));
}
