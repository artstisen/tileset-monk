using System.Globalization;
using AsciiCanvas;

namespace TilesetMonk.App;

internal sealed partial class MonkApp
{
    private static readonly string[] _hints =
    [
        "L paint, R pick",
        "Alt+L erase",
        "M or Ctrl+L drag scroll",
        "Tile: L brush, R edit",
        "Color: L fg, R bg",
        "Ctrl+wheel/+/- zoom",
        "Ctrl+0 zoom reset",
        "F1 help, Ctrl+Z undo",
    ];

    /// <summary>Redraws the whole screen and presents it. Tile glyphs and the palette go out with the same frame as the cells.</summary>
    private void Draw()
    {
        var document = _session.Document;
        _adjuster.Refresh(_session);
        if (_appearanceChanged)
        {
            CanvasMapping.ApplyTilesets(canvas, document.Tileset, _session.Tiles);
            _appearanceChanged = false;
        }

        CloseStaleEditors();

        // A palette grown too large for the editor's colors (a color added while it is open) closes the editor.
        if (_colorEditor is { Target: not ColorEditorTarget.PictureColor } open
            && document.Palette.Count + EditorColorCount(open.Target) > Session.MaxColors)
        {
            _colorEditor = null;
        }

        // The editors belong to the Tiles tab, but for a picture color's, which belongs to the Pre tab: opening one (by a command)
        // shows that tab.
        if (_tab == PanelTab.Pre && (_editingTile is not null || _colorEditor is { Target: not ColorEditorTarget.PictureColor }))
        {
            ShowTab(PanelTab.Tiles);
        }

        if (_tab == PanelTab.Tiles && _colorEditor is { Target: ColorEditorTarget.PictureColor })
        {
            _colorEditor = null;
        }

        if (_colorEditor is null)
        {
            _hexInput = false;
        }

        var editor = _colorEditor;
        var preview = _tab == PanelTab.Pre && UpdatePreview() is not null ? _previewPalette : null;
        canvas.Palette = preview is not null
            ? PreCanvasPalette(preview, document.Outline.Color)
            : BuildCanvasPalette(document, editor is { Target: ColorEditorTarget.PictureColor } ? null : editor);

        // While the outline color is edited, the outline is shown in it, also when the outline is off.
        var showOutline = _tab == PanelTab.Tiles && (document.Outline.Visible || editor is { Target: ColorEditorTarget.Outline });
        canvas.GlyphOutline = showOutline ? new GlyphOutline(CanvasMapping.OutlineColor, document.Outline.Width) : null;
        canvas.Title = $"Tileset Monk - {DocumentName()}{(_session.IsDirty ? "*" : string.Empty)}";
        var layout = Layout;
        ClampView();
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
        else
        {
            DrawDocument(layout);
            if (editor is not null)
            {
                DrawColorEditor(layout, editor);
            }
        }

        canvas.VLine(layout.SeparatorColumn, layout.View.Y, layout.View.Height, BoxStyle.SingleLine, new CellStyle(UiColors.Dim, UiColors.Panel));
        DrawPanel(layout);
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
        var style = new CellStyle(UiColors.White, UiColors.Bar);
        canvas.Fill(new CellRect(0, 0, layout.Columns, 1), ' ', style);
        var text = string.Create(
            CultureInfo.InvariantCulture,
            $" Tileset Monk   {DocumentName()}{(_session.IsDirty ? " *" : string.Empty)}   {document.Columns} x {document.Rows}   zoom {canvas.FontSize:0.#}");
        if (_hover is var (x, y) && x >= 0 && y >= 0 && x < document.Columns && y < document.Rows)
        {
            var cell = document[x, y];
            text += string.Create(CultureInfo.InvariantCulture, $"   cell {x},{y}: tile {cell.Tile} fg {cell.Foreground} bg {cell.Background}");
        }

        canvas.Write(0, 0, text, style);
    }

    private void DrawDocument(ScreenLayout layout)
    {
        var document = _session.Document;
        var view = layout.View;
        var outside = new CellStyle(UiColors.Dim, UiColors.Void);

        // While the canvas color is edited, the empty cells in it are shown in the color chosen so far, in the slot after the
        // editor's swatches.
        var canvasEdit = _colorEditor is { Target: ColorEditorTarget.Canvas } editor ? editor.Original : (uint?)null;
        var preview = CellColor.FromIndex((byte)(_editorFirst + ColorEditor.ColorCount));
        var canvasStyle = new CellStyle(preview, preview);
        for (var row = 0; row < view.Height; row++)
        {
            var y = _viewY + row;
            for (var column = 0; column < view.Width; column++)
            {
                var x = _viewX + column;
                if (x < document.Columns && y < document.Rows)
                {
                    var cell = document[x, y];
                    var style = canvasEdit is { } old && _session.IsEmpty(cell) && document.Palette[cell.Background] == old
                        ? canvasStyle
                        : CanvasMapping.StyleFor(cell);
                    canvas.SetCell(view.X + column, view.Y + row, CanvasMapping.RuneFor(cell.Tile), style);
                }
                else
                {
                    canvas.SetCell(view.X + column, view.Y + row, ' ', outside);
                }
            }
        }
    }

    private void DrawTileEditor(ScreenLayout layout, int index)
    {
        var tileset = _session.Tiles;
        var tile = tileset[index];
        var grid = layout.Editor(tileset.Width, tileset.Height);
        var view = layout.View;
        canvas.Write(view.X + 2, view.Y, $"Tile {index}: {tile.Name}", new CellStyle(UiColors.Accent, UiColors.Panel));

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
        var style = new CellStyle(SlotOf(brush.Foreground), SlotOf(brush.Background));
        for (var y = 0; y < 6; y++)
        {
            for (var x = 0; x < 12; x++)
            {
                canvas.SetCell(left + x, grid.Top + 1 + y, CanvasMapping.PanelRuneFor(index), style);
            }
        }

        canvas.Write(left, grid.Top + 8, "Click or drag to set/clear pixels.", new CellStyle(UiColors.Dim, UiColors.Panel));
        canvas.Write(left, grid.Top + 9, "Esc or 'done' to finish.", new CellStyle(UiColors.Dim, UiColors.Panel));
    }

    // The canvas palette: the document's colors, then the colors of the panel's palette that no cell was painted with yet, then
    // the color editor's swatches. While a color is edited, the picture shows the color chosen so far. Building it each frame is
    // cheap (256 entries). Sets _colorSlots (the canvas slot of each panel color) and _editorFirst.
    private ColorPalette BuildCanvasPalette(TileDocument document, ColorEditor? editor)
    {
        var colors = _session.Colors;
        var documentColors = document.Palette;
        var room = Session.MaxColors - documentColors.Count - (editor is null ? 0 : EditorColorCount(editor.Target));
        List<uint> extra = [];
        _colorSlots = new int[colors.Count];
        for (var i = 0; i < colors.Count; i++)
        {
            if (_session.DocumentColorOf(i) is { } slot)
            {
                _colorSlots[i] = slot;
            }
            else if (extra.Count < room)
            {
                _colorSlots[i] = documentColors.Count + extra.Count;
                extra.Add(colors[i]);
            }
            else
            {
                // No slot left: the nearest color shows it (the panel only; painting uses the real color).
                _colorSlots[i] = documentColors.Nearest(colors[i]);
            }
        }

        _editorFirst = documentColors.Count + extra.Count;
        var outline = document.Outline.Color;
        switch (editor?.Target)
        {
            case null:
                return CanvasMapping.PaletteFor(documentColors, outline, [.. extra]);
            case ColorEditorTarget.PaletteColor:
                foreach (var painted in _session.DocumentColorsOf(editor.Index))
                {
                    documentColors = documentColors.With(painted, editor.Current);
                }

                if (_colorSlots[editor.Index] >= document.Palette.Count)
                {
                    extra[_colorSlots[editor.Index] - document.Palette.Count] = editor.Current;
                }

                return CanvasMapping.PaletteFor(documentColors, outline, [.. extra, .. editor.Colors()]);
            case ColorEditorTarget.Outline:
                return CanvasMapping.PaletteFor(documentColors, editor.Current, [.. extra, .. editor.Colors()]);
            default:
                return CanvasMapping.PaletteFor(documentColors, outline, [.. extra, .. editor.Colors(), editor.Current]);
        }
    }

    private CellColor SlotOf(int paletteColor) => CellColor.FromIndex((byte)_colorSlots[paletteColor]);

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
        canvas.Write(place.Left, place.Top + 2, $"Old {ColorMath.ToHex(editor.Original)}", dim);
        canvas.Write(place.New.X, place.Top + 2, $"New {ColorMath.ToHex(editor.Current)}", text);
        canvas.Fill(place.Old, ' ', new CellStyle(UiColors.Text, Slot(0)));
        canvas.Fill(place.New, ' ', new CellStyle(UiColors.Text, Slot(1)));
        canvas.Write(
            place.Hex.X,
            place.Hex.Y,
            " Hex ",
            _hexInput ? new CellStyle(UiColors.Black, UiColors.Accent) : new CellStyle(UiColors.White, UiColors.Bar));
        if (paletteCount > 0)
        {
            canvas.Write(place.Left, place.PaletteTop - 1, "Palette: start from a color", dim);
            for (var i = 0; i < palette.Count; i++)
            {
                var (column, row) = place.PaletteSwatch(i);
                canvas.Write(column, row, "  ", new CellStyle(UiColors.Text, SlotOf(i)));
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
        canvas.Write(place.Left, place.HintsTop + 1, "Enter/New: use. Esc: cancel", dim);
    }

    // Black or white, whichever stands out on the color.
    private static CellColor InkFor(uint color) =>
        ColorMath.Distance(color, 0) > ColorMath.Distance(color, 0xFFFFFF) ? UiColors.Black : UiColors.White;

    private void DrawHelp(ScreenLayout layout)
    {
        var view = layout.View;
        var rows = layout.HelpRows;
        var last = Math.Max(0, _helpLines.Length - rows);
        _helpTop = Math.Clamp(_helpTop, 0, last);
        for (var i = 0; i < rows && _helpTop + i < _helpLines.Length; i++)
        {
            var line = _helpLines[_helpTop + i];
            var heading = !line.StartsWith(' ');
            canvas.Write(view.X + 1, view.Y + 1 + i, line, new CellStyle(heading ? UiColors.Accent : UiColors.Text, UiColors.Panel));
        }

        // The buttons show only when the help is longer than the view; one that cannot scroll further is dimmed.
        if (last > 0)
        {
            var button = new CellStyle(UiColors.White, UiColors.Bar);
            var dimmed = new CellStyle(UiColors.Dim, UiColors.Bar);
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

        var tiles = _session.Tiles;
        canvas.Write(x0, layout.TilesHeadingRow, string.Create(CultureInfo.InvariantCulture, $"Tiles ({tiles.Count})"), heading);
        var glyphStyle = new CellStyle(UiColors.PixelSet, UiColors.PixelClear);
        for (var i = 0; i < tiles.Count; i++)
        {
            var (column, row) = layout.TileCell(i);
            canvas.SetCell(column, row, CanvasMapping.PanelRuneFor(i), glyphStyle);
            if (i == brush.Tile)
            {
                var marker = i == _editingTile ? ('<', '>') : ('[', ']');
                canvas.SetCell(column - 1, row, marker.Item1, heading);
                canvas.SetCell(column + 1, row, marker.Item2, heading);
            }
        }

        canvas.Write(x0, layout.TileInfoRow, $"#{brush.Tile} {tiles[brush.Tile].Name}", dim);

        // The tilesets: < and > step through them, + adds a copy of the one shown.
        var library = _session.Library;
        var button = new CellStyle(UiColors.White, UiColors.Bar);
        canvas.Write(layout.TilesetPreviousColumn, layout.TilesetRow, " < ", button);
        canvas.Write(
            layout.TilesetPreviousColumn + 4,
            layout.TilesetRow,
            string.Create(CultureInfo.InvariantCulture, $"{library.Selected + 1}/{library.Count}"),
            text);
        canvas.Write(layout.TilesetNextColumn, layout.TilesetRow, " > ", button);
        canvas.Write(
            layout.TilesetAddColumn,
            layout.TilesetRow,
            " + ",
            library.Count < TilesetLibrary.MaxSets ? button : new CellStyle(UiColors.Dim, UiColors.Bar));
        canvas.Write(layout.TilesetAddColumn + 4, layout.TilesetRow, "sets", dim);
        canvas.Write(
            x0,
            layout.RandomRow,
            " Random ",
            _session.RandomTiles ? new CellStyle(UiColors.Black, UiColors.Accent) : new CellStyle(UiColors.White, UiColors.Bar));
        canvas.Write(x0 + 9, layout.RandomRow, _session.RandomTiles ? "on" : "off", _session.RandomTiles ? text : dim);
        canvas.Write(
            layout.RenderColumn,
            layout.RandomRow,
            " Render ",
            _session.SourceImage is not null ? new CellStyle(UiColors.Black, UiColors.Accent) : new CellStyle(UiColors.Dim, UiColors.Bar));

        canvas.Write(layout.SwapColorsColumn, layout.PaletteHeaderRow, " / ", new CellStyle(UiColors.White, UiColors.Bar));
        // The heading says which palette is shown: the picture palette (as picked from the picture, sampled from another one, or
        // edited by hand), or a saved one.
        var palettes = _session.Palettes;
        var colors = _session.Colors;
        var paletteKind = !palettes.PictureSelected ? "saved"
            : !_session.KeepPalette ? "picture"
            : _session.SampledPalette ? "sampled" : "edited";
        canvas.Write(x0, layout.PaletteHeaderRow, string.Create(CultureInfo.InvariantCulture, $"Palette ({colors.Count}, {paletteKind})"), heading);
        for (var i = 0; i < colors.Count; i++)
        {
            var (column, row) = layout.SwatchCell(i);
            var label = (i == brush.Foreground ? "F" : " ") + (i == brush.Background ? "B" : " ");
            canvas.Write(column, row, label, new CellStyle(InkFor(colors[i]), SlotOf(i)));
        }

        // The palettes: < and > step through them, + adds a copy of the one shown.
        canvas.Write(layout.TilesetPreviousColumn, layout.PaletteSetRow, " < ", button);
        canvas.Write(
            layout.TilesetPreviousColumn + 4,
            layout.PaletteSetRow,
            string.Create(CultureInfo.InvariantCulture, $"{palettes.Selected + 1}/{palettes.Count}"),
            text);
        canvas.Write(layout.TilesetNextColumn, layout.PaletteSetRow, " > ", button);
        canvas.Write(
            layout.TilesetAddColumn,
            layout.PaletteSetRow,
            " + ",
            palettes.SavedCount < PaletteLibrary.MaxSets ? button : new CellStyle(UiColors.Dim, UiColors.Bar));
        canvas.Write(layout.TilesetAddColumn + 4, layout.PaletteSetRow, "sets", dim);

        var brushText = string.Create(
            CultureInfo.InvariantCulture,
            $"fg {brush.Foreground} {ColorMath.ToHex(colors[brush.Foreground])}  bg {brush.Background}");
        canvas.Write(x0, layout.BrushRow, "Brush ", text);
        var brushStyle = new CellStyle(SlotOf(brush.Foreground), SlotOf(brush.Background));
        for (var i = 0; i < 3; i++)
        {
            canvas.SetCell(x0 + 6 + i, layout.BrushRow, CanvasMapping.PanelRuneFor(brush.Tile), brushStyle);
        }

        canvas.Write(x0 + 10, layout.BrushRow, brush.Mode.ToString().ToLowerInvariant(), text);
        canvas.Write(x0, layout.BrushRow + 1, brushText, dim);
        canvas.Write(x0, layout.AdjustHeadingRow, "Adjust palette", heading);
        foreach (var (kind, label) in (ReadOnlySpan<(AdjustKind, string)>)
            [(AdjustKind.Saturation, "Sat"), (AdjustKind.Hue, "Hue"), (AdjustKind.Lightness, "Light"), (AdjustKind.Brightness, "Bright"), (AdjustKind.Contrast, "Contrast")])
        {
            var (column, _) = layout.AdjustKindCell(kind);
            canvas.Write(column, layout.AdjustKindRowOf(kind), label, kind == _adjuster.Kind ? new CellStyle(UiColors.Black, UiColors.Accent) : text);
        }

        canvas.Write(layout.AdjustMinusColumn, layout.AdjustButtonRow, "  -  ", button);
        canvas.Write(layout.AdjustMinusColumn + 6, layout.AdjustButtonRow, _adjuster.Describe(_adjuster.Kind), text);
        canvas.Write(layout.AdjustPlusColumn, layout.AdjustButtonRow, "  +  ", button);
        canvas.Write(layout.PanelLeft, layout.AdjustResetRow, " Reset ", _adjuster.IsAdjusted ? button : new CellStyle(UiColors.Dim, UiColors.Bar));
        canvas.Write(layout.PanelLeft + 8, layout.AdjustResetRow, _adjuster.Summary(), _adjuster.IsAdjusted ? text : dim);

        var outline = document.Outline;
        canvas.Write(x0, layout.OutlineHeadingRow, "Outline", heading);
        canvas.Write(x0 + 8, layout.OutlineHeadingRow, ColorMath.ToHex(outline.Color), dim);
        canvas.Write(x0, layout.OutlineControlRow, outline.Visible ? " On  " : " Off ", outline.Visible ? new CellStyle(UiColors.Black, UiColors.Accent) : button);
        canvas.Write(layout.OutlineMinusColumn, layout.OutlineControlRow, " - ", button);
        canvas.Write(
            layout.OutlineMinusColumn + 4,
            layout.OutlineControlRow,
            string.Create(CultureInfo.InvariantCulture, $"{outline.Width:0.00}"),
            outline.Visible ? text : dim);
        canvas.Write(layout.OutlinePlusColumn, layout.OutlineControlRow, " + ", button);
        canvas.Write(layout.OutlineColorColumn, layout.OutlineControlRow, "   ", new CellStyle(UiColors.Text, CanvasMapping.OutlineColor));

        var gridColumns = _gridColumns ?? document.Columns;
        var gridText = gridColumns == document.Columns
            ? string.Create(CultureInfo.InvariantCulture, $"{document.Columns}x{document.Rows}")
            : string.Create(CultureInfo.InvariantCulture, $"{document.Columns}x{document.Rows} > {gridColumns}x{_session.RowsForColumns(gridColumns)}");
        canvas.Write(x0, layout.GridHeadingRow, "Grid", heading);
        canvas.Write(x0 + 5, layout.GridHeadingRow, gridText, gridColumns == document.Columns ? dim : text);
        canvas.Write(x0, layout.GridControlRow, " - ", button);
        canvas.Write(x0 + 4, layout.GridControlRow, gridColumns.ToString(CultureInfo.InvariantCulture), text);
        canvas.Write(layout.GridPlusColumn, layout.GridControlRow, " + ", button);
        canvas.Write(
            layout.GridResampleColumn,
            layout.GridControlRow,
            " Resample ",
            gridColumns == document.Columns ? new CellStyle(UiColors.Dim, UiColors.Bar) : button);

        // The canvas color (the color most empty cells show) is a palette color, so the swatch can use its canvas slot.
        var canvasColor = _session.CanvasColor;
        var canvasEdited = _colorEditor is { Target: ColorEditorTarget.Canvas } canvasEditor ? canvasEditor.Current : canvasColor;
        canvas.Write(x0, layout.CanvasHeadingRow, "Canvas", heading);
        canvas.Write(x0 + 7, layout.CanvasHeadingRow, canvasEdited is { } shown ? ColorMath.ToHex(shown) : "no empty cells", dim);
        if (canvasColor is { } color)
        {
            var slot = _colorEditor is { Target: ColorEditorTarget.Canvas }
                ? _editorFirst + ColorEditor.ColorCount
                : document.Palette.Colors.ToList().IndexOf(color);
            canvas.Write(x0, layout.CanvasControlRow, "   ", new CellStyle(UiColors.Text, CellColor.FromIndex((byte)slot)));
            canvas.Write(x0 + 4, layout.CanvasControlRow, "empty cells", dim);
        }

        for (var i = 0; i < _hints.Length; i++)
        {
            canvas.Write(x0, layout.HintsTop + i, _hints[i], dim);
        }
    }

    private void DrawCommandLine(ScreenLayout layout)
    {
        var row = layout.CommandRow;
        var prompt = new CellStyle(UiColors.Accent, UiColors.Panel);
        if (_confirm is not null)
        {
            // The question is on the message line; the command line waits for the answer.
            var end = canvas.Write(0, row, "Yes or no? (y/n) ", new CellStyle(UiColors.Black, UiColors.Accent));
            canvas.SetCursor(end, row);
            canvas.CursorVisible = true;
            return;
        }

        if (_hexInput)
        {
            // The color editor waits for a color code; the text typed is on the command line after this prompt.
            var hexStart = canvas.Write(0, row, "Hex color: ", new CellStyle(UiColors.Black, UiColors.Accent));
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
