using System.Globalization;
using AsciiCanvas;

namespace TilesetMonk.App;

public sealed partial class MonkApp
{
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

        canvas.VLine(layout.SeparatorColumn, layout.View.Y, layout.View.Height, BoxStyle.SingleLine, UiColors.Hint);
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

    // A tile and a color of the drawing as commands take them: the number in the tileset or palette shown, else the name or #rrggbb.
    private string TileLabel(Tile tile)
    {
        var index = _session.Tiles.Tiles.Index().FirstOrDefault(other => other.Item == tile, (Index: -1, Item: tile)).Index;
        return index >= 0 ? index.ToString(CultureInfo.InvariantCulture) : $"'{tile.Name}'";
    }

    private string ColorLabel(byte color) =>
        _session.PaletteIndexOf(color) is { } index ? index.ToString(CultureInfo.InvariantCulture) : ColorMath.ToHex(_session.Document.Palette[color]);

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
            text += string.Create(
                CultureInfo.InvariantCulture,
                $"   cell {x},{y}: tile {TileLabel(document.Tileset[cell.Tile])} fg {ColorLabel(cell.Foreground)} bg {ColorLabel(cell.Background)}");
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
        canvas.Write(view.X + 2, view.Y, $"Tile {index}: {tile.Name}", UiColors.Heading);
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
        canvas.Write(left, grid.Top, "Preview", UiColors.Hint);
        var style = new CellStyle(CellColor.FromIndex(brush.Foreground), CellColor.FromIndex(brush.Background));
        for (var y = 0; y < 6; y++)
        {
            for (var x = 0; x < 12; x++)
            {
                canvas.SetCell(left + x, grid.Top + 1 + y, CanvasMapping.RuneFor(index), style);
            }
        }

        canvas.Write(left, grid.Top + 8, "Click or drag to set/clear pixels.", UiColors.Hint);
        canvas.Write(left, grid.Top + 9, "Done or Esc to finish.", UiColors.Hint);
    }

    // The canvas palette: the colors of the panel's palette (color i in slot i), then the canvas color's swatch (in the
    // Pixel tab the pixel color's, in the Out tab the edge color's), then the color
    // editor's swatches. The drawing is a picture with its colors in it (DrawDrawing), so only the panel and the editor need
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

    private void DrawCommandLine(ScreenLayout layout)
    {
        var row = layout.CommandRow;
        var prompt = UiColors.Heading;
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
