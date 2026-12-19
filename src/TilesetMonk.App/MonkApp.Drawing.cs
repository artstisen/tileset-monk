using System.Globalization;
using AsciiCanvas;

namespace TilesetMonk.App;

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

    /// <summary>Redraws the whole screen and presents it. Tile glyphs and the palette go out with the same frame as the cells.</summary>
    private void Draw()
    {
        var document = _session.Document;
        _adjuster.Refresh(_session);
        if (_appearanceChanged)
        {
            CanvasMapping.ApplyTileset(canvas, _session.Tiles);
            _appearanceChanged = false;
        }

        CloseStaleEditors();

        // A palette grown too large for the editor's colors (a color added while it is open) closes the editor.
        if (_colorEditor is { Target: not ColorEditorTarget.PictureColor } open
            && _session.Colors.Count + EditorColorCount(open.Target) > Session.MaxColors)
        {
            _colorEditor = null;
        }

        // The editors belong to the Tiles tab, but for a picture color's, which belongs to the Pre tab: opening one (by a command)
        // shows that tab.
        if (_tab == PanelTab.Pre && (_editingTile is not null || _colorEditor is { Target: not ColorEditorTarget.PictureColor }))
        {
            ShowTab(PanelTab.Tiles);
        }

        // A tile editor opened by a command shows the Tiles tab, and so does a color editor opened in the Out tab.
        if ((_tab == PanelTab.Pixel && _editingTile is not null) || (_tab == PanelTab.Out && (_editingTile is not null || _colorEditor is not null)))
        {
            ShowTab(PanelTab.Tiles);
        }

        if (_tab != PanelTab.Pre && _colorEditor is { Target: ColorEditorTarget.PictureColor })
        {
            _colorEditor = null;
        }

        EndHexInputWithoutEditor();

        // The tileset manager belongs to the Tiles tab, and a color editor opened takes its place.
        if (_tab != PanelTab.Tiles || _colorEditor is not null)
        {
            _managerOpen = false;
        }

        var editor = _colorEditor;
        var preview = _tab == PanelTab.Pre ? UpdatePreview() : null;
        canvas.Palette = _tab == PanelTab.Pre
            ? PreCanvasPalette(document.Outline.Color)
            : BuildCanvasPalette(document, editor is { Target: ColorEditorTarget.PictureColor } ? null : editor);

        canvas.Title = $"Tileset Monk - {DocumentName()}{(_session.IsDirty ? "*" : string.Empty)}";
        KeepBrushTileShown();
        var layout = Layout;
        ClampDrawing();
        canvas.PictureLayer = null;
        canvas.Clear(UiColors.Normal);
        DrawStatus(layout);
        if (_showHelp)
        {
            DrawHelp(layout);
        }
        else if (_tab == PanelTab.Pre)
        {
            DrawPreview(layout);
            if (preview is not null && editor is { Target: ColorEditorTarget.PictureColor })
            {
                DrawColorEditor(layout, editor);
            }
        }
        else if (_editingTile is { } tile)
        {
            DrawTileEditor(layout, tile);
        }
        else if (_managerOpen)
        {
            DrawManager(layout);
        }
        else
        {
            DrawDrawing(layout, editor);
            if (editor is not null)
            {
                DrawColorEditor(layout, editor);
            }
        }

        canvas.VLine(layout.SeparatorColumn, layout.View.Y, layout.View.Height, BoxStyle.SingleLine, new CellStyle(UiColors.Dim, UiColors.Panel));
        DrawPanel(layout);
        DrawButtonRow(layout);
        canvas.Write(1, layout.MessageRow, _message, new CellStyle(_messageIsError ? UiColors.Error : UiColors.Text, UiColors.Panel));
        DrawCommandLine(layout);
        canvas.Present();
    }

    private string DocumentName() =>
        _session.ProjectPath is { } project ? Path.GetFileName(project)
        : _session.SourceImage is { } source ? Path.GetFileName(source)
        : "untitled";

    private void DrawStatus(ScreenLayout layout)
    {
        var document = _session.Document;
        var style = UiColors.Button;
        canvas.Fill(new CellRect(0, 0, layout.Columns, 1), ' ', style);
        var text = string.Create(
            CultureInfo.InvariantCulture,
            $" Tileset Monk   {DocumentName()}{(_session.IsDirty ? " *" : string.Empty)}   {document.Columns} x {document.Rows}   zoom {_drawing.Zoom:0.##}");
        if (_tab == PanelTab.Pixel)
        {
            if (_hover is var (pixelX, pixelY) && _session.ColorAt(pixelX, pixelY) is { } color)
            {
                text += string.Create(CultureInfo.InvariantCulture, $"   pixel {pixelX},{pixelY}: {ColorMath.ToHex(color)}");
            }
        }
        else if (_hover is var (x, y) && x >= 0 && y >= 0 && x < document.Columns && y < document.Rows)
        {
            var cell = document[x, y];
            text += string.Create(CultureInfo.InvariantCulture, $"   cell {x},{y}: tile {cell.Tile} fg {cell.Foreground} bg {cell.Background}");
        }

        canvas.Write(0, 0, text, style);
    }

    private void DrawTileEditor(ScreenLayout layout, int index)
    {
        var tileset = _session.Tiles;
        var tile = tileset[index];
        var grid = layout.Editor(tileset.Width, tileset.Height);
        var view = layout.View;
        using var clip = canvas.PushClip(view);
        canvas.Write(view.X + 2, view.Y, $"Tile {index}: {tile.Name}", new CellStyle(UiColors.Accent, UiColors.Panel));
        canvas.Write(layout.EditorDoneColumn, view.Y, " Done ", UiColors.ButtonActive);

        // Blocks keep a one-cell seam to the right and below when they are big enough, which reads as a grid.
        var seamX = grid.BlockWidth >= 4 ? 1 : 0;
        var seamY = grid.BlockHeight >= 3 ? 1 : 0;
        for (var y = 0; y < tileset.Height; y++)
        {
            for (var x = 0; x < tileset.Width; x++)
            {
                var block = grid.Block(x, y);
                var color = tile.Mask[x, y] ? UiColors.PixelSet : UiColors.PixelClear;
                canvas.Fill(new CellRect(block.X, block.Y, block.Width - seamX, block.Height - seamY), ' ', new CellStyle(UiColors.Text, color));
            }
        }

        // Preview: the tile repeated, in the brush colors, as it appears in a picture.
        var brush = _session.Brush;
        var left = grid.Right + 3;
        canvas.Write(left, grid.Top, "Preview", new CellStyle(UiColors.Dim, UiColors.Panel));
        var style = new CellStyle(CellColor.FromIndex(brush.Foreground), CellColor.FromIndex(brush.Background));
        for (var y = 0; y < 6; y++)
        {
            for (var x = 0; x < 12; x++)
            {
                canvas.SetCell(left + x, grid.Top + 1 + y, CanvasMapping.RuneFor(index), style);
            }
        }

        canvas.Write(left, grid.Top + 8, "Click or drag to set/clear pixels.", new CellStyle(UiColors.Dim, UiColors.Panel));
        canvas.Write(left, grid.Top + 9, "Done or Esc to finish.", new CellStyle(UiColors.Dim, UiColors.Panel));
    }

    // The canvas palette: the colors of the panel's palette (color i in slot i), then the canvas color's swatch (in the
    // Pixel tab the pixel color's, in the Out tab the edge color's), then the color
    // editor's swatches. The drawing is a picture with colors of its own (DrawDrawing), so only the panel and the editor need
    // slots. While a palette color is edited, its swatch shows the color chosen so far. Sets _canvasSlot and _editorFirst.
    private ColorPalette BuildCanvasPalette(TileDocument document, ColorEditor? editor)
    {
        var colors = editor is { Target: ColorEditorTarget.PaletteColor } edited ? _session.Colors.With(edited.Index, editor.Current) : _session.Colors;
        var canvasColor = editor is { Target: ColorEditorTarget.Canvas } ? editor.Current
            : _tab == PanelTab.Out ? _session.Frame.EdgeOf(document)
            : _tab == PanelTab.Pixel ? _session.OtherPixelColor ?? colors[_session.Brush.Foreground]
            : _session.CanvasColor ?? 0;
        var outline = editor is { Target: ColorEditorTarget.Outline } ? editor.Current : document.Outline.Color;

        // A full palette (240 colors) leaves no slot for the canvas color: its swatch shows the nearest color of the palette.
        _canvasSlot = colors.Count < Session.MaxColors ? colors.Count : colors.Nearest(canvasColor);
        _editorFirst = colors.Count + 1;
        if (colors.Count >= Session.MaxColors)
        {
            return CanvasMapping.PaletteFor(colors, outline);
        }

        return editor is null
            ? CanvasMapping.PaletteFor(colors, outline, [canvasColor])
            : CanvasMapping.PaletteFor(colors, outline, [canvasColor, .. editor.Colors()]);
    }

    private void DrawColorEditor(ScreenLayout layout, ColorEditor editor)
    {
        var palette = _session.Colors;
        var paletteCount = EditorPaletteCount(editor);
        var place = ColorEditorLayout.For(layout.View, paletteCount);
        var text = UiColors.Normal;
        var dim = new CellStyle(UiColors.Dim, UiColors.Panel);
        var heading = new CellStyle(UiColors.Accent, UiColors.Panel);
        var first = _editorFirst;
        CellColor Slot(int slot) => CellColor.FromIndex((byte)(first + slot));

        using var clip = canvas.PushClip(layout.View);
        canvas.Box(place.Box, BoxStyle.SingleLine, new CellStyle(UiColors.Accent, UiColors.Panel), fill: true);
        var title = editor.Target switch
        {
            ColorEditorTarget.PaletteColor => string.Create(CultureInfo.InvariantCulture, $"Color {editor.Index}"),
            ColorEditorTarget.Outline => "Outline color",
            ColorEditorTarget.PictureColor => "Picture color",
            _ => "Canvas color",
        };
        canvas.Write(place.Left, place.Top, title, heading);
        canvas.Write(place.Done.X, place.Done.Y, " Done ", UiColors.ButtonActive);
        canvas.Write(place.Left, place.Top + 2, $"Old {ColorMath.ToHex(editor.Original)}", dim);
        canvas.Write(place.New.X, place.Top + 2, $"New {ColorMath.ToHex(editor.Current)}", text);
        canvas.Fill(place.Old, ' ', new CellStyle(UiColors.Text, Slot(0)));
        canvas.Fill(place.New, ' ', new CellStyle(UiColors.Text, Slot(1)));
        canvas.Write(
            place.Hex.X,
            place.Hex.Y,
            " Hex ",
            _hexInput ? UiColors.ButtonActive : UiColors.Button);
        if (paletteCount > 0)
        {
            canvas.Write(place.Left, place.PaletteTop - 1, "Palette: start from a color", dim);
            for (var i = 0; i < palette.Count; i++)
            {
                var (column, row) = place.PaletteSwatch(i);
                canvas.Write(column, row, "  ", new CellStyle(UiColors.Text, CellColor.FromIndex((byte)i)));
            }
        }

        canvas.Write(place.Left, place.GridTop - 1, "Hue left/right, lighter up", dim);
        for (var light = ColorEditor.Reach; light >= -ColorEditor.Reach; light--)
        {
            for (var hue = -ColorEditor.Reach; hue <= ColorEditor.Reach; hue++)
            {
                var swatch = place.GridSwatch(hue, light);
                var color = Slot(ColorEditorLayout.GridSlot(hue, light));
                canvas.Fill(swatch, ' ', new CellStyle(UiColors.Text, color));
                if (hue == 0 && light == 0)
                {
                    canvas.Write(swatch.X + 1, swatch.Y, "<>", new CellStyle(InkFor(editor.Current), color));
                }
            }
        }

        canvas.Write(place.Left, place.SaturationTop - 1, "Less saturated ... more", dim);
        for (var saturation = -ColorEditor.Reach; saturation <= ColorEditor.Reach; saturation++)
        {
            var color = Slot(ColorEditorLayout.SaturationSlot(saturation));
            canvas.Fill(place.SaturationSwatch(saturation), ' ', new CellStyle(UiColors.Text, color));
        }

        canvas.Write(place.Left, place.HintsTop, "Click: select. Old: reset", dim);
        canvas.Write(place.Left, place.HintsTop + 1, "Done/Enter: use. Esc: cancel", dim);
    }

    // Black or white, whichever stands out on the color.
    private static CellColor InkFor(uint color) =>
        ColorMath.Distance(color, 0) > ColorMath.Distance(color, 0xFFFFFF) ? UiColors.Black : UiColors.White;

    private void DrawHelp(ScreenLayout layout)
    {
        var view = layout.View;
        using var clip = canvas.PushClip(view);
        var rows = layout.HelpRows;
        var last = Math.Max(0, _helpLines.Length - rows);
        _helpTop = Math.Clamp(_helpTop, 0, last);
        for (var i = 0; i < rows && _helpTop + i < _helpLines.Length; i++)
        {
            var line = _helpLines[_helpTop + i];
            var heading = !line.StartsWith(' ');
            canvas.Write(view.X + 1, view.Y + 1 + i, line, new CellStyle(heading ? UiColors.Accent : UiColors.Text, UiColors.Panel));
        }

        // Close needs no hit test: a click anywhere on the help but on the scroll buttons closes it.
        canvas.Write(layout.HelpCloseColumn, view.Y, " Close ", UiColors.ButtonActive);

        // The scroll buttons show only when the help is longer than the view; one that cannot scroll further is dimmed.
        if (last > 0)
        {
            var button = UiColors.Button;
            var dimmed = UiColors.ButtonDim;
            canvas.Write(layout.HelpButtonColumn, view.Y + 1, " \u25B2 ", _helpTop > 0 ? button : dimmed);
            canvas.Write(layout.HelpButtonColumn, view.Y + rows, " \u25BC ", _helpTop < last ? button : dimmed);
        }
    }

    private void DrawPanel(ScreenLayout layout)
    {
        var document = _session.Document;
        var brush = _session.Brush;
        var panel = layout.Panel;
        var x0 = layout.PanelLeft;
        var heading = new CellStyle(UiColors.Accent, UiColors.Panel);
        var dim = new CellStyle(UiColors.Dim, UiColors.Panel);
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

        // The canvas color (the color most empty cells show) has a canvas slot of its own for the swatch (BuildCanvasPalette).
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
            new CellStyle(UiColors.Accent, UiColors.Panel));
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
            canvas.Write(layout.PanelLeft, top + i, hint, new CellStyle(UiColors.Dim, UiColors.Panel));
        }
    }

    private void DrawButtonRow(ScreenLayout layout)
    {
        foreach (var (_, column, label) in layout.ActionButtons())
        {
            canvas.Write(column, layout.ButtonRow, label, UiColors.Button);
        }

        // The drawing's zoom, at the right under the view, next to the panel.
        var row = layout.ButtonRow;
        canvas.Write(layout.ZoomMinusColumn, row, " - ", UiColors.Button);
        canvas.Write(layout.ZoomValueColumn, row, string.Create(CultureInfo.InvariantCulture, $"{_drawing.Zoom,5:0.##}"), UiColors.Normal);
        canvas.Write(layout.ZoomPlusColumn, row, " + ", UiColors.Button);
        canvas.Write(layout.ZoomFitColumn, row, " Fit ", UiColors.Button);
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
            canvas.Write(layout.TilesetAddColumn + 4, row, "sets", new CellStyle(UiColors.Dim, UiColors.Panel));
        }
    }

    private void DrawCommandLine(ScreenLayout layout)
    {
        var row = layout.CommandRow;
        var prompt = new CellStyle(UiColors.Accent, UiColors.Panel);
        if (_confirm is not null)
        {
            // The question is on the message line; the command line waits for the answer.
            var end = canvas.Write(0, row, "Yes or no? (y/n) ", UiColors.ButtonActive);
            canvas.SetCursor(end, row);
            canvas.CursorVisible = true;
            return;
        }

        if (_hexInput)
        {
            // The color editor waits for a color code; the text typed is on the command line after this prompt.
            var hexStart = canvas.Write(0, row, "Hex color: ", UiColors.ButtonActive);
            canvas.Write(hexStart, row, _commandLine.Text, UiColors.Normal);
            canvas.SetCursor(hexStart + CharWidth.Of(_commandLine.Text.AsSpan(0, _commandLine.Caret)), row);
            canvas.CursorVisible = true;
            return;
        }

        canvas.Write(0, row, "> ", prompt);

        // Long lines scroll so the caret stays visible.
        var text = _commandLine.Text;
        var room = Math.Max(1, layout.Columns - 3);
        var start = Math.Max(0, _commandLine.Caret - room);
        var visible = text[start..Math.Min(text.Length, start + room)];
        canvas.Write(2, row, visible, UiColors.Normal);
        canvas.SetCursor(2 + CharWidth.Of(text.AsSpan(start, _commandLine.Caret - start)), row);
        canvas.CursorVisible = true;
    }
}
