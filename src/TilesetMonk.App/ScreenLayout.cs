using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>
/// Where things are on the screen, and what is under a cell. Pure math, so drawing and mouse handling agree and it can be tested.
/// <code>
/// row 0        status bar
/// rows 1..     document view (or tile editor) | separator | panel: tabs, then tiles, palette, brush, hints (or the Pre, Pixel or Out tab)
/// row R-3      buttons that write commands (Open, Save, Export PNG, Export SVG, Colors from), Clear, Help and zoom
/// row R-2      message
/// row R-1      command line
/// </code>
/// </summary>
public readonly record struct ScreenLayout(int Columns, int Rows, int TileCount, int ColorCount, int TileTop = 0, PanelTab Tab = PanelTab.Tiles)
{
    /// <summary>The most tile rows the panel shows at once; a larger tileset scrolls (<see cref="TileTop"/>).</summary>
    public const int TileRowsShown = 3;

    // A blank column after the separator (which is the view's last column), 27 columns of controls (the tabs need them all) and an empty
    // column on the right, so nothing touches the window's edge.
    private const int PanelWidth = 29;
    private const int TilesPerRow = 8;
    public const int SwatchesPerRow = 12;

    private static readonly (ActionButton Button, string Label)[] _actionButtons =
    [
        (ActionButton.Open, " Open "),
        (ActionButton.Save, " Save "),
        (ActionButton.ExportPng, " Export PNG "),
        (ActionButton.ExportSvg, " Export SVG "),
        (ActionButton.ColorsFrom, " Colors from "),
        (ActionButton.Help, " Help "),
        (ActionButton.Clear, " Clear "),
    ];

    public CellRect View => new(0, 1, Math.Max(1, Columns - PanelWidth - 1), Math.Max(1, Rows - 4));

    public CellRect Panel => new(Math.Max(0, Columns - PanelWidth), 1, PanelWidth, Math.Max(1, Rows - 4));

    /// <summary>The row of the buttons that write commands, above the message line.</summary>
    public int ButtonRow => Rows - 3;

    /// <summary>
    /// The buttons of <see cref="ButtonRow"/>, from the left, one column apart: those that end before the zoom buttons, so in a
    /// small window the last ones are left out and the zoom buttons, which the view needs, always fit.
    /// </summary>
    public IEnumerable<(ActionButton Button, int Column, string Label)> ActionButtons()
    {
        var column = 1;
        foreach (var (button, label) in _actionButtons)
        {
            if (column + label.Length >= ZoomMinusColumn)
            {
                yield break;
            }

            yield return (button, column, label);
            column += label.Length + 1;
        }
    }

    /// <summary>The first column of the zoom buttons at the right of <see cref="ButtonRow"/>, under the view: " - ", the zoom, " + " and " Fit ".</summary>
    public int ZoomMinusColumn => ZoomPlusColumn - 10;

    /// <summary>The first column of the zoom's value, 5 wide, between - and +.</summary>
    public int ZoomValueColumn => ZoomMinusColumn + 4;

    public int ZoomPlusColumn => ZoomFitColumn - 4;

    public int ZoomFitColumn => Math.Max(0, View.Right - 6);

    /// <summary>-1 for zoom out, 1 for zoom in, 0 for Fit, or null.</summary>
    public int? ZoomButtonAt(int column, int row) =>
        row != ButtonRow ? null
        : Within(column, ZoomFitColumn, 5) ? 0
        : MinusPlusAt(column, ZoomMinusColumn, ZoomPlusColumn, 3);

    /// <summary>The button of <see cref="ButtonRow"/> under a cell, or null.</summary>
    public ActionButton? ActionButtonAt(int column, int row)
    {
        if (row != ButtonRow)
        {
            return null;
        }

        foreach (var (button, start, label) in ActionButtons())
        {
            if (Within(column, start, label.Length))
            {
                return button;
            }
        }

        return null;
    }

    public int SeparatorColumn => View.Right;

    public int MessageRow => Rows - 2;

    public int CommandRow => Rows - 1;

    public int PanelLeft => Panel.X + 1;

    /// <summary>The row of the tabs, at the top of the panel.</summary>
    public int TabRow => Panel.Y;

    /// <summary>The first column of the Pre tab (" Pre ", 5 wide).</summary>
    public int PreTabColumn => PanelLeft;

    /// <summary>The first column of the Tiles tab (" Tiles ", 7 wide).</summary>
    public int TilesTabColumn => PanelLeft + 6;

    /// <summary>The first column of the Pixel tab (" Pixel ", 7 wide).</summary>
    public int PixelTabColumn => PanelLeft + 14;

    /// <summary>The first column of the Out tab (" Out ", 5 wide).</summary>
    public int OutTabColumn => PanelLeft + 22;

    /// <summary>The heading of the Out tab.</summary>
    public int OutHeadingRow => TabRow + 2;

    /// <summary>The row of the frame's size: &lt; (3 wide), the size (13 wide) and &gt;; the size's name is under it.</summary>
    public int OutSizeRow => OutHeadingRow + 1;

    public int OutSizeColumn => PanelLeft + 4;

    public int OutNextSizeColumn => PanelLeft + 18;

    /// <summary>The row of the scale: a label, -, the value and +; what the frame covers is under it.</summary>
    public int OutScaleRow => OutSizeRow + 3;

    /// <summary>The row of the frame's corner and Center (" Center ", 8 wide).</summary>
    public int OutPlaceRow => OutScaleRow + 3;

    public int OutCenterColumn => PanelLeft + 17;

    public int OutStyleRow => OutPlaceRow + 3;

    /// <summary>The row of the edge color: a label, its swatch and its code (24 wide in all).</summary>
    public int OutEdgeRow => OutStyleRow + 2;

    /// <summary>The row of Export PNG and Export SVG (12 wide each).</summary>
    public int OutExportRow => OutTextsHeadingRow + 6;

    /// <summary>The heading of the texts written into the file: title, author and copyright, a row each, and the program.</summary>
    public int OutTextsHeadingRow => OutEdgeRow + 2;

    public int OutTextRow(int field) => OutTextsHeadingRow + 1 + field;

    /// <summary>The first column of a text's button, 16 wide.</summary>
    public int OutTextColumn => PanelLeft + 10;

    /// <summary>The text under a cell (0 the title, 1 the author, 2 the copyright), or null.</summary>
    public int? OutTextAt(int column, int row) =>
        row >= OutTextRow(0) && row <= OutTextRow(2) && Within(column, PanelLeft, 26) ? row - OutTextRow(0) : null;

    public int OutSvgColumn => PanelLeft + 13;

    public int OutHintsTop => OutExportRow + 2;

    /// <summary>-1 for &lt;, 1 for &gt;, 0 for the size between them, or null.</summary>
    public int? OutSizeButtonAt(int column, int row) =>
        row != OutSizeRow ? null
        : Within(column, OutSizeColumn, 13) ? 0
        : MinusPlusAt(column, PanelLeft, OutNextSizeColumn, 3);

    /// <summary>-1 for the - of the scale, 1 for +, or null.</summary>
    public int? OutScaleButtonAt(int column, int row) =>
        row == OutScaleRow ? MinusPlusAt(column, PreMinusColumn, PrePlusColumn, 3) : null;

    public bool IsOutCenter(int column, int row) => row == OutPlaceRow && Within(column, OutCenterColumn, 8);

    /// <summary>The checkbox of the lines through the middle of the frame ("[x] center lines", 16 wide), under the corner.</summary>
    public bool IsOutLines(int column, int row) => row == OutPlaceRow + 1 && Within(column, PanelLeft, 16);

    /// <summary>Where a style's button is (its name with a space on each side).</summary>
    public (int Column, int Width) OutStyleCell(PixelStyle style) => style switch
    {
        PixelStyle.Square => (PanelLeft, 8),
        PixelStyle.Gap => (PanelLeft + 9, 5),
        _ => (PanelLeft + 15, 9),
    };

    /// <summary>The style under a cell, or null.</summary>
    public PixelStyle? OutStyleAt(int column, int row)
    {
        foreach (var style in Enum.GetValues<PixelStyle>())
        {
            var (start, width) = OutStyleCell(style);
            if (row == OutStyleRow && Within(column, start, width))
            {
                return style;
            }
        }

        return null;
    }

    public bool IsOutEdge(int column, int row) => row == OutEdgeRow && Within(column, PanelLeft, 24);

    /// <summary>The export button under a cell, or null.</summary>
    public ActionButton? OutExportAt(int column, int row) =>
        row != OutExportRow ? null
        : Within(column, PanelLeft, 12) ? ActionButton.OutPng
        : Within(column, OutSvgColumn, 12) ? ActionButton.OutSvg
        : null;

    /// <summary>The heading of the Pixel tab.</summary>
    public int PixelHeadingRow => TabRow + 2;

    /// <summary>The row of the checkbox that shows the pixel layer ("[x] show", 8 wide) and of Clear pixels.</summary>
    public int PixelLayerRow => PixelHeadingRow + 4;

    /// <summary>The first column of Clear pixels (" Clear pixels ", 14 wide).</summary>
    public int ClearPixelsColumn => PanelLeft + 10;

    /// <summary>The row with the pixel color: its swatch and code.</summary>
    public int PixelColorRow => PaletteSetRow + 2;

    public int PixelHintsTop => PixelColorRow + 2;

    /// <summary>Where a tool's button is (its name with a space on each side), in two rows under the heading.</summary>
    public (int Column, int Row, int Width) PixelToolCell(PixelTool tool) => tool switch
    {
        PixelTool.Pencil => (PanelLeft, PixelHeadingRow + 1, 8),
        PixelTool.Erase => (PanelLeft + 9, PixelHeadingRow + 1, 7),
        PixelTool.Fill => (PanelLeft, PixelHeadingRow + 2, 6),
        _ => (PanelLeft + 9, PixelHeadingRow + 2, 6),
    };

    /// <summary>The Pixel tab's tool under a cell, or null.</summary>
    public PixelTool? PixelToolAt(int column, int row)
    {
        foreach (var tool in Enum.GetValues<PixelTool>())
        {
            var (start, toolRow, width) = PixelToolCell(tool);
            if (row == toolRow && Within(column, start, width))
            {
                return tool;
            }
        }

        return null;
    }

    /// <summary>The Stamp button (" Stamp ", 7 wide), right of the tools: writes a command, as the button row does.</summary>
    public int StampColumn => PanelLeft + 16;

    public int StampRow => PixelHeadingRow + 2;

    public bool IsStamp(int column, int row) => row == StampRow && Within(column, StampColumn, 7);

    public bool IsPixelsShown(int column, int row) => row == PixelLayerRow && Within(column, PanelLeft, 8);

    public bool IsClearPixels(int column, int row) => row == PixelLayerRow && Within(column, ClearPixelsColumn, 14);

    /// <summary>The heading of the Tiles tab: "Tiles (n)".</summary>
    public int TilesHeadingRow => TabRow + 2;

    public int TilesTop => TilesHeadingRow + 1;

    /// <summary>The tile rows shown: those of the tileset, at most <see cref="TileRowsShown"/>.</summary>
    public int TileRows => Math.Clamp(RowsFor(TileCount, TilesPerRow), 1, TileRowsShown);

    /// <summary>The highest first tile row the panel scrolls to.</summary>
    public int MaxTileTop => Math.Max(0, RowsFor(TileCount, TilesPerRow) - TileRowsShown);

    // Tile rows are two apart: glyphs fill their cells, so rows right below each other would merge into one picture.
    public int TileInfoRow => TilesTop + (TileRows * 2) - 1;

    /// <summary>The column of the tiles' scroll marks (▲ at the first tile row, ▼ at the last), right of the tiles, 2 wide.</summary>
    public int TileScrollColumn => PanelLeft + (TilesPerRow * 3);

    /// <summary>-1 for the ▲ mark (scroll up), 1 for ▼ (scroll down), or null; the marks are there only when the tiles scroll.</summary>
    public int? TileScrollAt(int column, int row) =>
        MaxTileTop == 0 || !Within(column, TileScrollColumn, 2) ? null
        : row == TilesTop ? -1
        : row == TilesTop + ((TileRows - 1) * 2) ? 1
        : null;

    /// <summary>True for a cell of the tile area (the tile rows and the rows between them), where the wheel scrolls the tiles.</summary>
    public bool InTiles(int column, int row) =>
        row >= TilesTop && row < TileInfoRow && Within(column, PanelLeft, (TilesPerRow * 3) + 2);

    /// <summary>
    /// The first column of the use button (" use 16 ", at most 9 wide) at the right of the tile info row: how many tiles converting
    /// and Random use.
    /// </summary>
    public int TileCountColumn => TilesetAddColumn;

    public bool IsTileCount(int column, int row) => row == TileInfoRow && Within(column, TileCountColumn, 9);

    /// <summary>The tilesets row, under the tiles: &lt; (3 wide), the number shown of all, &gt; and + (3 wide each).</summary>
    public int TilesetRow => TileInfoRow + 1;

    public int TilesetPreviousColumn => PanelLeft;

    public int TilesetNextColumn => PanelLeft + 10;

    public int TilesetAddColumn => PanelLeft + 14;

    /// <summary>The row with the Random button (8 wide), under the tilesets row.</summary>
    public int RandomRow => TilesetRow + 1;

    /// <summary>The palette's heading; the palette is in the Tiles tab and, under the layer's row, in the Pixel tab.</summary>
    public int PaletteHeaderRow => Tab == PanelTab.Pixel ? PixelLayerRow + 2 : RandomRow + 2;

    /// <summary>
    /// The "/" button that swaps the brush's foreground and background: 3 wide at the end of the palette heading, after even the
    /// longest heading ("Palette (240, sampled)").
    /// </summary>
    public int SwapColorsColumn => PanelLeft + 22;

    public bool IsSwapColors(int column, int row) => row == PaletteHeaderRow && Within(column, SwapColorsColumn, 3);

    /// <summary>-1 for the tilesets' &lt; button, 1 for &gt;, 0 for +, or null.</summary>
    public int? TilesetButtonAt(int column, int row) =>
        SetButtonAt(column, row, TilesetRow);

    /// <summary>The first column of Manage (" Manage ", 8 wide) at the end of the tilesets row: opens the tileset manager.</summary>
    public int ManageColumn => TilesetAddColumn + 4;

    public bool IsManage(int column, int row) => row == TilesetRow && Within(column, ManageColumn, 8);

    public bool IsRandomToggle(int column, int row) => row == RandomRow && Within(column, PanelLeft, 8);

    /// <summary>The first column of Render (" Render ", 8 wide) on the Random row: converts the picture with the tileset shown.</summary>
    public int RenderColumn => TilesetAddColumn;

    public bool IsRender(int column, int row) => row == RandomRow && Within(column, RenderColumn, 8);

    /// <summary>The tab under a cell, or null.</summary>
    public PanelTab? TabAt(int column, int row) =>
        row != TabRow ? null
        : Within(column, PreTabColumn, 5) ? PanelTab.Pre
        : Within(column, TilesTabColumn, 7) ? PanelTab.Tiles
        : Within(column, PixelTabColumn, 7) ? PanelTab.Pixel
        : Within(column, OutTabColumn, 5) ? PanelTab.Out
        : null;

    /// <summary>The heading of the Pre tab.</summary>
    public int PreHeadingRow => TabRow + 2;

    /// <summary>The row of a preprocessing value: a label, - , the value and +.</summary>
    public int PreRow(PreSetting setting) => PreHeadingRow + 1 + (int)setting;

    public int PreMinusColumn => PanelLeft + 8;

    public int PrePlusColumn => PanelLeft + 17;

    /// <summary>The row of Invert (" Invert ", 8 wide, at the left) and the color mode (7 wide, <see cref="PreModeColumn"/>).</summary>
    public int PreModeRow => PreRow(LastPreSetting) + 1;

    public int PreModeColumn => PanelLeft + 10;

    /// <summary>The row of the Reset and Process buttons.</summary>
    public int PreActionRow => PreModeRow + 2;

    /// <summary>The first column of Process (" Process ", 9 wide); Reset (" Reset ", 7 wide) is at the left.</summary>
    public int PreProcessColumn => PanelLeft + 9;

    /// <summary>The heading of the tile generator in the Pre tab.</summary>
    public int GenerateHeadingRow => PreActionRow + 2;

    /// <summary>The row of the tile count to generate: a label, -, the count and +.</summary>
    public int GenerateCountRow => GenerateHeadingRow + 1;

    /// <summary>The row of the variety (pixels every two tiles differ by): a label, -, the value and +.</summary>
    public int GenerateVarietyRow => GenerateHeadingRow + 2;

    /// <summary>The row of the Generate button (" Generate ", 10 wide, at the left).</summary>
    public int GenerateButtonRow => GenerateHeadingRow + 4;

    /// <summary>The heading of the list of color changes.</summary>
    public int ShiftHeadingRow => GenerateButtonRow + 2;

    /// <summary>The row of the range of a color change: a label, -, the range and +.</summary>
    public int ShiftRangeRow => ShiftHeadingRow + 1;

    /// <summary>The row of a color change: old and new color, the new color's code, its range, and x to remove it.</summary>
    public int ShiftRow(int index) => ShiftRangeRow + 2 + index;

    /// <summary>The first column of a color change's x button (3 wide).</summary>
    public int ShiftRemoveColumn => PanelLeft + 21;

    public int PreHintsTop => ShiftRow(Preprocessing.MaxShifts) + 1;

    public bool IsPreInvert(int column, int row) => row == PreModeRow && Within(column, PanelLeft, 8);

    public bool IsPreMode(int column, int row) => row == PreModeRow && Within(column, PreModeColumn, 7);

    /// <summary>-1 for the - of the range row, 1 for +, or null.</summary>
    public int? ShiftRangeButtonAt(int column, int row) =>
        row == ShiftRangeRow ? MinusPlusAt(column, PreMinusColumn, PrePlusColumn, 3) : null;

    /// <summary>The color change row and the part of it under a cell, or null; the row may hold no change.</summary>
    public (int Index, ShiftPart Part)? ShiftAt(int column, int row)
    {
        var index = row - ShiftRow(0);
        if (index < 0 || index >= Preprocessing.MaxShifts || column < PanelLeft || column >= ShiftRemoveColumn + 3)
        {
            return null;
        }

        var part = column >= ShiftRemoveColumn ? ShiftPart.Remove
            : column >= PanelLeft + 3 && column < PanelLeft + 5 ? ShiftPart.Edit
            : ShiftPart.Select;
        return (index, part);
    }

    /// <summary>-1 for the - of a row (<see cref="GenerateCountRow"/> or <see cref="GenerateVarietyRow"/>), 1 for +, or null.</summary>
    public int? GenerateButtonAt(int column, int row) =>
        row == GenerateCountRow || row == GenerateVarietyRow ? MinusPlusAt(column, PreMinusColumn, PrePlusColumn, 3) : null;

    public bool IsGenerate(int column, int row) => row == GenerateButtonRow && Within(column, PanelLeft, 10);

    private static PreSetting LastPreSetting => PreSetting.Sharpen;

    /// <summary>The value and direction (-1 for -, 1 for +) of a Pre tab button under a cell, or null.</summary>
    public (PreSetting Setting, int Direction)? PreButtonAt(int column, int row)
    {
        var index = row - PreRow(PreSetting.Dark);
        if (index < 0 || index > (int)LastPreSetting)
        {
            return null;
        }

        return MinusPlusAt(column, PreMinusColumn, PrePlusColumn, 3) is { } direction ? ((PreSetting)index, direction) : null;
    }

    public bool IsPreReset(int column, int row) => row == PreActionRow && Within(column, PanelLeft, 7);

    public bool IsPreProcess(int column, int row) => row == PreActionRow && Within(column, PreProcessColumn, 9);

    /// <summary>Rows of help text the view shows, from the second row of the view down.</summary>
    public int HelpRows => Math.Max(1, View.Height - 1);

    /// <summary>First column of the help's scroll buttons: up at the first help row, down at the last.</summary>
    public int HelpButtonColumn => Math.Max(View.X, View.Right - 4);

    /// <summary>
    /// The column of the help's Close (" Close ", 7 wide), three cells left of the scroll buttons. It is in the view's first row,
    /// above the help's lines, so it covers no text.
    /// </summary>
    public int HelpCloseColumn => Math.Max(View.X, HelpButtonColumn - 10);

    /// <summary>-1 for the help's up button, 1 for the down button, or null.</summary>
    public int? HelpButtonAt(int column, int row) =>
        column < HelpButtonColumn || column >= HelpButtonColumn + 3 ? null
        : row == View.Y + 1 ? -1
        : row == View.Y + HelpRows ? 1
        : null;

    public int SwatchesTop => PaletteHeaderRow + 1;

    public int PaletteSetRow => SwatchesTop + RowsFor(ColorCount, SwatchesPerRow);

    public int? PaletteButtonAt(int column, int row) =>
        SetButtonAt(column, row, PaletteSetRow);

    public int BrushRow => PaletteSetRow + 2;

    /// <summary>The brush mode's word on the brush row (6 wide): a click goes to the next mode.</summary>
    public bool IsBrushMode(int column, int row) => row == BrushRow && column >= PanelLeft + 10 && column < PanelLeft + 16;

    public int AdjustHeadingRow => BrushRow + 3;

    /// <summary>The row with Sat, Hue and Light, which choose what the buttons below change.</summary>
    public int AdjustKindRow => AdjustHeadingRow + 1;

    /// <summary>The row with the - and + buttons and the total between them.</summary>
    public int AdjustButtonRow => AdjustKindRow + 2;

    /// <summary>The row with the Reset button and the totals, one row below the buttons so they stand apart.</summary>
    public int AdjustResetRow => AdjustButtonRow + 2;

    public int OutlineHeadingRow => AdjustResetRow + 2;

    /// <summary>The row with the On/Off button (5 wide), the - and + buttons for the width (3 wide) and the width between them.</summary>
    public int OutlineControlRow => OutlineHeadingRow + 1;

    public int OutlineMinusColumn => PanelLeft + 7;

    public int OutlinePlusColumn => PanelLeft + 16;

    /// <summary>The outline color button: a swatch 3 wide, one empty cell after the + button. A click opens the color editor.</summary>
    public int OutlineColorColumn => OutlinePlusColumn + 4;

    public bool IsOutlineColor(int column, int row) =>
        row == OutlineControlRow && Within(column, OutlineColorColumn, 3);

    /// <summary>The row of the Fill blanks button (" Fill blanks ", 13 wide), under the outline controls.</summary>
    public int FillBlanksRow => OutlineControlRow + 1;

    public bool IsFillBlanks(int column, int row) => row == FillBlanksRow && Within(column, PanelLeft, 13);

    /// <summary>The column of the checkbox right of Fill blanks ("[x] auto", 8 wide).</summary>
    public int AutoFillColumn => PanelLeft + 14;

    public bool IsAutoFill(int column, int row) => row == FillBlanksRow && Within(column, AutoFillColumn, 8);

    /// <summary>The row with the offset of the shades Fill blanks uses: - and + in the columns of the outline's, the value between them.</summary>
    public int ShadeOffsetRow => FillBlanksRow + 1;

    public int? ShadeOffsetButtonAt(int column, int row) =>
        row == ShadeOffsetRow ? MinusPlusAt(column, OutlineMinusColumn, OutlinePlusColumn, 3) : null;

    /// <summary>The Grid heading, with the size now and any size it will get from Resample.</summary>
    public int GridHeadingRow => ShadeOffsetRow + 2;

    /// <summary>The row with - (3 wide), the column count, + (3 wide) and Resample (10 wide).</summary>
    public int GridControlRow => GridHeadingRow + 1;

    public int GridPlusColumn => PanelLeft + 9;

    public int GridResampleColumn => PanelLeft + 13;

    /// <summary>The Canvas heading, with the color of the empty cells.</summary>
    public int CanvasHeadingRow => GridControlRow + 2;

    /// <summary>The row with the canvas color button: a swatch 3 wide at the start. A click opens the color editor.</summary>
    public int CanvasControlRow => CanvasHeadingRow + 1;

    public int HintsTop => CanvasControlRow + 2;

    public bool IsCanvasColor(int column, int row) => row == CanvasControlRow && Within(column, PanelLeft, 3);

    /// <summary>-1 for the grid's - button, 1 for its + button, or null.</summary>
    public int? GridButtonAt(int column, int row) =>
        row == GridControlRow ? MinusPlusAt(column, PanelLeft, GridPlusColumn, 3) : null;

    public bool IsGridResample(int column, int row) =>
        row == GridControlRow && Within(column, GridResampleColumn, 10);

    public bool IsOutlineToggle(int column, int row) => row == OutlineControlRow && Within(column, PanelLeft, 5);

    /// <summary>-1 for the width's - button, 1 for its + button, or null.</summary>
    public int? OutlineButtonAt(int column, int row) =>
        row == OutlineControlRow ? MinusPlusAt(column, OutlineMinusColumn, OutlinePlusColumn, 3) : null;

    /// <summary>The Reset button: 7 wide at the start of <see cref="AdjustResetRow"/>.</summary>
    public bool IsAdjustReset(int column, int row) => row == AdjustResetRow && Within(column, PanelLeft, 7);

    /// <summary>The first column and width of each kind's label in <see cref="AdjustKindRow"/>.</summary>
    public (int Column, int Width) AdjustKindCell(AdjustKind kind) => kind switch
    {
        AdjustKind.Saturation => (PanelLeft, 3),
        AdjustKind.Hue => (PanelLeft + 5, 3),
        AdjustKind.Lightness => (PanelLeft + 10, 5),
        AdjustKind.Brightness => (PanelLeft, 6),
        _ => (PanelLeft + 8, 8),
    };

    /// <summary>The row of a kind's label: Sat, Hue and Light in <see cref="AdjustKindRow"/>, Bright and Contrast in the next.</summary>
    public int AdjustKindRowOf(AdjustKind kind) => kind is AdjustKind.Brightness or AdjustKind.Contrast ? AdjustKindRow + 1 : AdjustKindRow;

    /// <summary>The first column of the - button (5 wide) and of the + button.</summary>
    public int AdjustMinusColumn => PanelLeft;

    public int AdjustPlusColumn => PanelLeft + 14;

    public AdjustKind? AdjustKindAt(int column, int row)
    {
        foreach (var kind in Enum.GetValues<AdjustKind>())
        {
            var (start, width) = AdjustKindCell(kind);
            if (row == AdjustKindRowOf(kind) && Within(column, start, width))
            {
                return kind;
            }
        }

        return null;
    }

    /// <summary>-1 for the - button, 1 for the + button, or null.</summary>
    public int? AdjustButtonAt(int column, int row) =>
        row == AdjustButtonRow ? MinusPlusAt(column, AdjustMinusColumn, AdjustPlusColumn, 5) : null;

    /// <summary>
    /// The cell of a tile's glyph in the panel, or null when its row is scrolled out of view; its brackets are one cell to each side.
    /// </summary>
    public (int Column, int Row)? TileCell(int tile)
    {
        var row = (tile / TilesPerRow) - TileTop;
        return row >= 0 && row < TileRows ? (PanelLeft + ((tile % TilesPerRow) * 3) + 1, TilesTop + (row * 2)) : null;
    }

    /// <summary>The first tile row to show so that <paramref name="tile"/> is in view, moving <see cref="TileTop"/> as little as it can.</summary>
    public int TileTopShowing(int tile)
    {
        var row = tile / TilesPerRow;
        return Math.Clamp(Math.Clamp(TileTop, row - TileRows + 1, row), 0, MaxTileTop);
    }

    /// <summary>The first of a swatch's two cells.</summary>
    public (int Column, int Row) SwatchCell(int color) => (PanelLeft + ((color % SwatchesPerRow) * 2), SwatchesTop + (color / SwatchesPerRow));

    public int? TileAt(int column, int row)
    {
        var x = column - PanelLeft;
        var y = row - TilesTop;
        if (x < 0 || y < 0 || x >= TilesPerRow * 3)
        {
            return null;
        }

        if (y % 2 != 0)
        {
            return null;
        }

        if (y / 2 >= TileRows)
        {
            return null;
        }

        var tile = (((y / 2) + TileTop) * TilesPerRow) + (x / 3);
        return tile < TileCount ? tile : null;
    }

    public int? SwatchAt(int column, int row)
    {
        var x = column - PanelLeft;
        var y = row - SwatchesTop;
        if (x < 0 || y < 0 || x >= SwatchesPerRow * 2)
        {
            return null;
        }

        var color = (y * SwatchesPerRow) + (x / 2);
        return color < ColorCount && y < RowsFor(ColorCount, SwatchesPerRow) ? color : null;
    }

    /// <summary>
    /// The tile editor's pixel grid in the view: each tile pixel is a block twice as wide as high (cells are about half as wide as
    /// high, so blocks look square), as large as fits.
    /// </summary>
    public EditorGrid Editor(int tileWidth, int tileHeight)
    {
        var view = View;
        var height = Math.Max(1, (view.Height - 4) / tileHeight);
        height = Math.Min(height, Math.Max(1, (view.Width - 30) / (tileWidth * 2)));
        return new EditorGrid(view.X + 2, view.Y + 2, height * 2, height, tileWidth, tileHeight);
    }

    /// <summary>The column of the tile editor's Done (" Done ", 6 wide), at the right of the title in the view's first row.</summary>
    public int EditorDoneColumn => Math.Max(View.X, View.Right - 8);

    /// <summary>True for a cell of the tile editor's Done.</summary>
    public bool IsEditorDone(int column, int row) => row == View.Y && Within(column, EditorDoneColumn, 6);

    private static int RowsFor(int count, int perRow) => (count + perRow - 1) / perRow;

    // True for a column from start up to, but not including, start + width.
    private static bool Within(int column, int start, int width) => column >= start && column < start + width;

    // -1 for a - button, 1 for a + button, both of the same width, or null.
    private static int? MinusPlusAt(int column, int minus, int plus, int width) =>
        Within(column, minus, width) ? -1 : Within(column, plus, width) ? 1 : null;

    // The row of the tilesets or the palettes: -1 for <, 1 for >, 0 for +, or null.
    private int? SetButtonAt(int column, int row, int setRow) =>
        row != setRow ? null
        : Within(column, TilesetPreviousColumn, 3) ? -1
        : Within(column, TilesetNextColumn, 3) ? 1
        : Within(column, TilesetAddColumn, 3) ? 0
        : null;
}
