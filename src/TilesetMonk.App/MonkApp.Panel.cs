using System.Globalization;
using AsciiCanvas;

namespace TilesetMonk.App;

// The panel of the Tiles tab, and the parts of it that other tabs share.
public sealed partial class MonkApp
{
    private static readonly string[] _hints =
    [
        "L paint, Alt+L erase",
        "R pick, M/Ctrl+L scroll",
        "Tile: L brush, R edit",
        "Color: L fg, R bg",
        "Ctrl: Z undo, wheel zoom",
    ];

    // Scrolls the panel's tiles by rows, within the tileset.
    private void ScrollTiles(int rows) => _tileTop = Math.Clamp(_tileTop + rows, 0, Layout.MaxTileTop);

    // A brush tile chosen anywhere (a command, a pick, the manager) is scrolled into view in the panel; a scroll by the user stays
    // until the brush tile changes.
    private void KeepBrushTileShown()
    {
        var brush = _session.Brush.Tile;
        if (brush != _shownBrushTile)
        {
            _tileTop = Layout.TileTopShowing(brush);
            _shownBrushTile = brush;
        }

        _tileTop = Math.Clamp(_tileTop, 0, Layout.MaxTileTop);
    }

    private void PressInPanel(MouseEvent mouse, ScreenLayout layout)
    {
        // Rows of a long panel can run below it, behind the message and command lines: only clicks in the panel count.
        if (!layout.Panel.Contains(mouse.Column, mouse.Row))
        {
            return;
        }

        if (_tab == PanelTab.Tiles && layout.TileScrollAt(mouse.Column, mouse.Row) is { } tileScroll)
        {
            ScrollTiles(tileScroll * ScreenLayout.TileRowsShown);
            return;
        }

        if (layout.TabAt(mouse.Column, mouse.Row) is { } tab)
        {
            Execute($"tab {tab.ToString().ToLowerInvariant()}");
            return;
        }

        if (_tab == PanelTab.Pre)
        {
            PressInPrePanel(mouse, layout);
            return;
        }

        if (_tab == PanelTab.Pixel)
        {
            PressInPixelPanel(mouse, layout);
            return;
        }

        if (_tab == PanelTab.Out)
        {
            PressInOutPanel(mouse, layout);
            return;
        }

        if (PressInPalette(mouse, layout))
        {
            return;
        }

        if (layout.IsBrushMode(mouse.Column, mouse.Row))
        {
            Execute($"brush {NextBrushMode(_session.Brush.Mode)}");
            return;
        }

        if (layout.AdjustKindAt(mouse.Column, mouse.Row) is { } kind)
        {
            _adjuster.Choose(kind);
            return;
        }

        if (layout.AdjustButtonAt(mouse.Column, mouse.Row) is { } direction)
        {
            // The editor's old color would no longer match the palette it changes.
            if (_colorEditor is { Target: ColorEditorTarget.PaletteColor })
            {
                _colorEditor = null;
            }

            _adjuster.Step(_session, direction);
            Say($"Palette {_adjuster.Kind.ToString().ToLowerInvariant()} {_adjuster.Describe(_adjuster.Kind)}; Reset goes back to the original.");
            return;
        }

        if (layout.TilesetButtonAt(mouse.Column, mouse.Row) is { } tilesetButton)
        {
            Execute(tilesetButton switch
            {
                -1 => "tileset prev",
                1 => "tileset next",
                _ => "tileset add",
            });
            return;
        }

        if (layout.IsManage(mouse.Column, mouse.Row))
        {
            Execute(_managerOpen ? "tileset done" : "tileset manage");
            return;
        }

        if (layout.IsRender(mouse.Column, mouse.Row))
        {
            Execute("process");
            return;
        }

        if (layout.IsTileCount(mouse.Column, mouse.Row))
        {
            Execute($"use {NextTileCount()}");
            return;
        }

        if (layout.IsRandomToggle(mouse.Column, mouse.Row))
        {
            Execute(_session.RandomTiles ? "random off" : "random on");
            return;
        }

        if (layout.GridButtonAt(mouse.Column, mouse.Row) is { } gridStep)
        {
            // About 10% a click, at least one column; Shift halves or doubles.
            var current = _gridColumns ?? _session.Document.Columns;
            var shift = (mouse.Modifiers & KeyModifiers.Shift) != 0;
            var next = gridStep > 0
                ? shift ? current * 2 : Math.Max(current + 1, (int)Math.Round(current * 1.1))
                : shift ? current / 2 : Math.Min(current - 1, (int)Math.Round(current / 1.1));
            _gridColumns = Math.Clamp(next, 1, TileDocument.MaxSize);
            Say(string.Create(
                CultureInfo.InvariantCulture,
                $"Grid {_gridColumns} x {_session.RowsForColumns(_gridColumns.Value)} after Resample (Shift+click halves or doubles)."));
            return;
        }

        if (layout.IsGridResample(mouse.Column, mouse.Row))
        {
            AskResample();
            return;
        }

        if (layout.IsOutlineColor(mouse.Column, mouse.Row))
        {
            OpenColorEditor(ColorEditorTarget.Outline);
            return;
        }

        if (layout.IsCanvasColor(mouse.Column, mouse.Row))
        {
            OpenColorEditor(ColorEditorTarget.Canvas);
            return;
        }

        if (layout.IsFillBlanks(mouse.Column, mouse.Row))
        {
            Execute("fill");
            return;
        }

        if (layout.IsAutoFill(mouse.Column, mouse.Row))
        {
            Execute(_session.AutoFillBlanks ? "fill auto off" : "fill auto on");
            return;
        }

        if (layout.ShadeOffsetButtonAt(mouse.Column, mouse.Row) is { } offsetStep)
        {
            // As the outline width, a row of clicks is one undo step. 0.1 a click, 1 with Shift.
            var step = (mouse.Modifiers & KeyModifiers.Shift) != 0 ? 1 : ColorMath.MinShadeOffset;
            var offset = Math.Clamp(_session.ShadeOffset + (offsetStep * step), ColorMath.MinShadeOffset, ColorMath.MaxShadeOffset);
            var before = _session.ShadeOffset;
            _session.SetShadeOffset(offset, checkpoint: !_offsetRow);

            // A click at the limit changes nothing and takes no undo step, so the next one still needs it.
            _offsetRow |= !before.Equals(_session.ShadeOffset);
            SayShadeOffset();
            return;
        }

        if (layout.IsOutlineToggle(mouse.Column, mouse.Row))
        {
            var outline = _session.Document.Outline with { Visible = !_session.Document.Outline.Visible };
            _session.SetOutline(outline);
            Say(outline.Visible ? "Outline on." : "Outline off.");
            return;
        }

        if (layout.OutlineButtonAt(mouse.Column, mouse.Row) is { } widthStep)
        {
            // Steps of 0.05 from 0.05 to 0.5; a row of clicks is one undo step, and changing the width switches the outline on.
            var current = _session.Document.Outline;
            var width = Math.Clamp(Math.Round((current.Width + (widthStep * 0.05)) * 20) / 20, 0.05, TileOutline.MaxWidth);
            _session.SetOutline(current with { Visible = true, Width = width }, checkpoint: !_outlineRow);
            _outlineRow |= current != _session.Document.Outline;
            Say(string.Create(CultureInfo.InvariantCulture, $"Outline width {width:0.00} of a tile pixel."));
            return;
        }

        if (layout.IsAdjustReset(mouse.Column, mouse.Row))
        {
            Say(_adjuster.Reset(_session) ? "Palette back to the original colors." : "The palette is not adjusted.");
            return;
        }

        if (layout.TileAt(mouse.Column, mouse.Row) is { } tile)
        {
            _session.Brush = _session.Brush with { Tile = tile };
            if (mouse.Button == MouseButton.Right || _editingTile is not null)
            {
                EditTile(tile);
            }
        }
    }

    // The palette's rows, which the Tiles tab and the Pixel tab share: true when the click was on one of their parts.
    private bool PressInPalette(MouseEvent mouse, ScreenLayout layout)
    {
        if (layout.PaletteButtonAt(mouse.Column, mouse.Row) is { } paletteButton)
        {
            Execute(paletteButton switch
            {
                -1 => "palette prev",
                1 => "palette next",
                _ => "palette add",
            });
            return true;
        }

        if (layout.IsSwapColors(mouse.Column, mouse.Row))
        {
            Execute("swap");
            return true;
        }

        if (layout.SwatchAt(mouse.Column, mouse.Row) is not { } color)
        {
            return false;
        }

        if (IsCommand(mouse))
        {
            OpenColorEditor(ColorEditorTarget.PaletteColor, color);
        }
        else if (mouse.Button == MouseButton.Right)
        {
            _session.Brush = _session.Brush with { Background = (byte)color };
        }
        else
        {
            _session.Brush = _session.Brush with { Foreground = (byte)color };
            _session.UsePaletteForPixels();
        }

        return true;
    }

    private void DrawPanel(ScreenLayout layout)
    {
        var document = _session.Document;
        var brush = _session.Brush;
        var panel = layout.Panel;
        var x0 = layout.PanelLeft;
        var heading = UiColors.Heading;
        var dim = UiColors.Hint;
        var text = UiColors.Normal;

        using var clip = canvas.PushClip(panel);
        DrawTabs(layout);
        if (_tab == PanelTab.Pre)
        {
            DrawPrePanel(layout);
            return;
        }

        if (_tab == PanelTab.Pixel)
        {
            DrawPixelPanel(layout);
            return;
        }

        if (_tab == PanelTab.Out)
        {
            DrawOutPanel(layout);
            return;
        }

        var tiles = _session.Tiles;
        canvas.Write(x0, layout.TilesHeadingRow, string.Create(CultureInfo.InvariantCulture, $"Tiles ({tiles.Count})"), heading);
        var glyphStyle = new CellStyle(UiColors.PixelSet, UiColors.PixelClear);
        // Tiles past the count used are dimmed: they can still be painted with, but converting and Random leave them out.
        var unusedStyle = new CellStyle(UiColors.Dim, UiColors.PixelClear);
        var used = _session.UsedTiles;
        for (var i = 0; i < tiles.Count; i++)
        {
            if (layout.TileCell(i) is not var (column, row))
            {
                continue;
            }

            canvas.SetCell(column, row, CanvasMapping.RuneFor(i), i < used ? glyphStyle : unusedStyle);
            if (i == brush.Tile)
            {
                var marker = i == _editingTile ? ('<', '>') : ('[', ']');
                canvas.SetCell(column - 1, row, marker.Item1, heading);
                canvas.SetCell(column + 1, row, marker.Item2, heading);
            }
        }

        // A tileset of more rows than the panel shows scrolls: ▲ and ▼ right of the first and last row, dimmed at the ends.
        if (layout.MaxTileTop > 0)
        {
            canvas.Write(layout.TileScrollColumn, layout.TilesTop, "\u25B2 ", layout.TileTop > 0 ? UiColors.Button : UiColors.ButtonDim);
            canvas.Write(
                layout.TileScrollColumn,
                layout.TilesTop + ((layout.TileRows - 1) * 2),
                "\u25BC ",
                layout.TileTop < layout.MaxTileTop ? UiColors.Button : UiColors.ButtonDim);
        }

        var info = $"#{brush.Tile} {tiles[brush.Tile].Name}";
        var infoWidth = layout.TileCountColumn - x0 - 1;
        canvas.Write(x0, layout.TileInfoRow, info.Length > infoWidth ? info[..infoWidth] : info, dim);
        canvas.Write(
            layout.TileCountColumn,
            layout.TileInfoRow,
            used < tiles.Count ? string.Create(CultureInfo.InvariantCulture, $" use {used} ") : " use all ",
            used < tiles.Count ? UiColors.ButtonActive : UiColors.Button);

        var library = _session.Library;
        DrawSetRow(layout, layout.TilesetRow, library.Selected, library.Count, library.Count < TilesetLibrary.MaxSets, manage: true);
        canvas.Write(
            x0,
            layout.RandomRow,
            " Random ",
            _session.RandomTiles ? UiColors.ButtonActive : UiColors.Button);
        canvas.Write(x0 + 9, layout.RandomRow, _session.RandomTiles ? "on" : "off", _session.RandomTiles ? text : dim);
        canvas.Write(
            layout.RenderColumn,
            layout.RandomRow,
            " Render ",
            _session.SourceImage is not null ? UiColors.ButtonActive : UiColors.ButtonDim);

        DrawPalette(layout);
        var colors = _session.Colors;
        var brushText = string.Create(
            CultureInfo.InvariantCulture,
            $"fg {brush.Foreground} {ColorMath.ToHex(colors[brush.Foreground])}  bg {brush.Background}");
        canvas.Write(x0, layout.BrushRow, "Brush ", text);
        var brushStyle = new CellStyle(CellColor.FromIndex(brush.Foreground), CellColor.FromIndex(brush.Background));
        for (var i = 0; i < 3; i++)
        {
            canvas.SetCell(x0 + 6 + i, layout.BrushRow, CanvasMapping.RuneFor(brush.Tile), brushStyle);
        }

        canvas.Write(x0 + 10, layout.BrushRow, brush.Mode.ToString().ToLowerInvariant(), text);
        canvas.Write(x0, layout.BrushRow + 1, brushText, dim);
        canvas.Write(x0, layout.AdjustHeadingRow, "Adjust palette", heading);
        foreach (var (kind, label) in (ReadOnlySpan<(AdjustKind, string)>)
            [(AdjustKind.Saturation, "Sat"), (AdjustKind.Hue, "Hue"), (AdjustKind.Lightness, "Light"), (AdjustKind.Brightness, "Bright"), (AdjustKind.Contrast, "Contrast")])
        {
            var (column, _) = layout.AdjustKindCell(kind);
            canvas.Write(column, layout.AdjustKindRowOf(kind), label, kind == _adjuster.Kind ? UiColors.ButtonActive : text);
        }

        canvas.Write(layout.AdjustMinusColumn, layout.AdjustButtonRow, "  -  ", UiColors.Button);
        canvas.Write(layout.AdjustMinusColumn + 6, layout.AdjustButtonRow, _adjuster.Describe(_adjuster.Kind), text);
        canvas.Write(layout.AdjustPlusColumn, layout.AdjustButtonRow, "  +  ", UiColors.Button);
        canvas.Write(layout.PanelLeft, layout.AdjustResetRow, " Reset ", _adjuster.IsAdjusted ? UiColors.Button : UiColors.ButtonDim);
        canvas.Write(layout.PanelLeft + 8, layout.AdjustResetRow, _adjuster.Summary(), _adjuster.IsAdjusted ? text : dim);

        var outline = document.Outline;
        canvas.Write(x0, layout.OutlineHeadingRow, "Outline", heading);
        canvas.Write(x0 + 8, layout.OutlineHeadingRow, ColorMath.ToHex(outline.Color), dim);
        canvas.Write(x0, layout.OutlineControlRow, outline.Visible ? " On  " : " Off ", outline.Visible ? UiColors.ButtonActive : UiColors.Button);
        canvas.Write(layout.OutlineMinusColumn, layout.OutlineControlRow, " - ", UiColors.Button);
        canvas.Write(
            layout.OutlineMinusColumn + 4,
            layout.OutlineControlRow,
            string.Create(CultureInfo.InvariantCulture, $"{outline.Width:0.00}"),
            outline.Visible ? text : dim);
        canvas.Write(layout.OutlinePlusColumn, layout.OutlineControlRow, " + ", UiColors.Button);
        canvas.Write(layout.OutlineColorColumn, layout.OutlineControlRow, "   ", new CellStyle(UiColors.Text, CanvasMapping.OutlineColor));

        var gridColumns = _gridColumns ?? document.Columns;
        var gridText = gridColumns == document.Columns
            ? string.Create(CultureInfo.InvariantCulture, $"{document.Columns}x{document.Rows}")
            : string.Create(CultureInfo.InvariantCulture, $"{document.Columns}x{document.Rows} > {gridColumns}x{_session.RowsForColumns(gridColumns)}");
        canvas.Write(x0, layout.GridHeadingRow, "Grid", heading);
        canvas.Write(x0 + 5, layout.GridHeadingRow, gridText, gridColumns == document.Columns ? dim : text);
        canvas.Write(x0, layout.GridControlRow, " - ", UiColors.Button);
        canvas.Write(x0 + 4, layout.GridControlRow, gridColumns.ToString(CultureInfo.InvariantCulture), text);
        canvas.Write(layout.GridPlusColumn, layout.GridControlRow, " + ", UiColors.Button);
        canvas.Write(
            layout.GridResampleColumn,
            layout.GridControlRow,
            " Resample ",
            gridColumns == document.Columns ? UiColors.ButtonDim : UiColors.Button);

        // The canvas color (the color most empty cells show) has a separate canvas slot for the swatch (BuildCanvasPalette).
        // Without one, no cell is empty and Fill blanks has nothing to do.
        var canvasColor = _session.CanvasColor;
        canvas.Write(x0, layout.FillBlanksRow, " Fill blanks ", canvasColor is not null ? UiColors.Button : UiColors.ButtonDim);
        canvas.Write(layout.AutoFillColumn, layout.FillBlanksRow, _session.AutoFillBlanks ? "[x] auto" : "[ ] auto", _session.AutoFillBlanks ? text : dim);
        var offset = _session.ShadeOffset;
        canvas.Write(x0, layout.ShadeOffsetRow, "Offset", dim);
        canvas.Write(layout.OutlineMinusColumn, layout.ShadeOffsetRow, " - ", offset > ColorMath.MinShadeOffset ? UiColors.Button : UiColors.ButtonDim);
        canvas.Write(layout.OutlineMinusColumn + 4, layout.ShadeOffsetRow, offset.ToString("0.0", CultureInfo.InvariantCulture), text);
        canvas.Write(layout.OutlinePlusColumn, layout.ShadeOffsetRow, " + ", offset < ColorMath.MaxShadeOffset ? UiColors.Button : UiColors.ButtonDim);
        var canvasEdited = _colorEditor is { Target: ColorEditorTarget.Canvas } canvasEditor ? canvasEditor.Current : canvasColor;
        canvas.Write(x0, layout.CanvasHeadingRow, "Canvas", heading);
        canvas.Write(x0 + 7, layout.CanvasHeadingRow, canvasEdited is { } shown ? ColorMath.ToHex(shown) : "no empty cells", dim);
        if (canvasColor is not null)
        {
            canvas.Write(x0, layout.CanvasControlRow, "   ", new CellStyle(UiColors.Text, CellColor.FromIndex((byte)_canvasSlot)));
            canvas.Write(x0 + 4, layout.CanvasControlRow, "empty cells", dim);
        }

        DrawHints(layout, layout.HintsTop, _hints);
    }

    // The palette's heading, swatches and set row, which the Tiles tab and the Pixel tab share.
    private void DrawPalette(ScreenLayout layout)
    {
        canvas.Write(layout.SwapColorsColumn, layout.PaletteHeaderRow, " / ", UiColors.Button);
        // The heading says which palette is shown: the picture palette (as picked from the picture, sampled from another one, or
        // edited by hand), or a saved one.
        var palettes = _session.Palettes;
        var colors = _session.Colors;
        var brush = _session.Brush;
        var paletteKind = !palettes.PictureSelected ? "saved"
            : !_session.KeepPalette ? "picture"
            : _session.SampledPalette ? "sampled" : "edited";
        canvas.Write(
            layout.PanelLeft,
            layout.PaletteHeaderRow,
            string.Create(CultureInfo.InvariantCulture, $"Palette ({colors.Count}, {paletteKind})"),
            UiColors.Heading);
        for (var i = 0; i < colors.Count; i++)
        {
            var (column, row) = layout.SwatchCell(i);
            var label = (i == brush.Foreground ? "F" : " ") + (i == brush.Background ? "B" : " ");
            canvas.Write(column, row, label, new CellStyle(InkFor(colors[i]), CellColor.FromIndex((byte)i)));
        }

        DrawSetRow(layout, layout.PaletteSetRow, palettes.Selected, palettes.Count, palettes.SavedCount < PaletteLibrary.MaxSets);
    }

    // Hint lines the panel has no room for are left out; the last line shown then points to the help, which has them all.
    private void DrawHints(ScreenLayout layout, int top, string[] hints)
    {
        var room = layout.Panel.Y + layout.Panel.Height - top;
        for (var i = 0; i < Math.Min(room, hints.Length); i++)
        {
            var hint = room < hints.Length && i == room - 1 ? "F1: help with all keys" : hints[i];
            canvas.Write(layout.PanelLeft, top + i, hint, UiColors.Hint);
        }
    }

    // The row of the tilesets or the palettes: < and > step through them, "n/count", and + adds a copy of the one shown.
    private void DrawSetRow(ScreenLayout layout, int row, int selected, int count, bool canAdd, bool manage = false)
    {
        canvas.Write(layout.TilesetPreviousColumn, row, " < ", UiColors.Button);
        canvas.Write(layout.TilesetPreviousColumn + 4, row, string.Create(CultureInfo.InvariantCulture, $"{selected + 1}/{count}"), UiColors.Normal);
        canvas.Write(layout.TilesetNextColumn, row, " > ", UiColors.Button);
        canvas.Write(layout.TilesetAddColumn, row, " + ", canAdd ? UiColors.Button : UiColors.ButtonDim);
        if (manage)
        {
            canvas.Write(layout.ManageColumn, row, " Manage ", _managerOpen ? UiColors.ButtonActive : UiColors.Button);
        }
        else
        {
            canvas.Write(layout.TilesetAddColumn + 4, row, "sets", UiColors.Hint);
        }
    }
}
