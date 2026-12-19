using System.Globalization;
using AsciiCanvas;

namespace TilesetMonk.App;

// The Pixel tab: drawing on the pixel layer over the tiles. The view shows the drawing, as in the Tiles tab.
internal sealed partial class MonkApp
{
    private static readonly string[] _pixelHints =
    [
        "L use the tool, R pick",
        "Alt+L erase",
        "M or Ctrl+L drag scroll",
        "Color: L choose, Ctrl edit",
        "Ctrl: Z undo, wheel zoom",
    ];

    private PixelTool _pixelTool = PixelTool.Pencil;

    // The tile pixel the stroke was at last.
    private (int X, int Y) _lastPixel;

    // The tile pixel under the pointer; it may lie outside the drawing.
    private (int X, int Y) PixelUnder(MouseEvent mouse, ScreenLayout layout) =>
        _drawing.CellAt(mouse.PixelX, mouse.PixelY, layout.View, CellSizeNow(), 1, 1);

    private void PressPixel(MouseEvent mouse, ScreenLayout layout)
    {
        var (x, y) = PixelUnder(mouse, layout);
        _lastPixel = (x, y);
        _strokeChanged = false;
        switch (mouse.Button)
        {
            case MouseButton.Left when (mouse.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0:
            case MouseButton.Middle:
                StartPan(mouse);
                break;
            case MouseButton.Left when _stamp is not null:
                MoveStampTo((x, y));
                PutStampDown();
                break;
            case MouseButton.Right when _stamp is not null:
                EndStamp();
                break;
            case MouseButton.Left when (mouse.Modifiers & KeyModifiers.Alt) != 0 || _pixelTool == PixelTool.Erase:
                _stroke = Stroke.RubPixels;
                StrokePixels([(x, y)]);
                break;
            case MouseButton.Left when _pixelTool == PixelTool.Pencil:
                _stroke = Stroke.DrawPixels;
                StrokePixels([(x, y)]);
                break;
            case MouseButton.Left when _pixelTool == PixelTool.Fill:
                RunSafely(() => FillAt(x, y));
                break;
            case MouseButton.Left or MouseButton.Right:
                if (_session.PickPixel(x, y) is { } color)
                {
                    _pixelTool = mouse.Button == MouseButton.Left ? PixelTool.Pencil : _pixelTool;
                    Say($"Pixel color {ColorMath.ToHex(color)}.");
                }

                break;
        }
    }

    private void FillAt(int x, int y)
    {
        var filled = _session.FillPixels(x, y);
        Say(filled == 0
            ? "Nothing to fill: the area already has this color."
            : string.Create(CultureInfo.InvariantCulture, $"{filled} pixels filled. Ctrl+Z undoes it."));
    }

    private void DragPixels(MouseEvent mouse, ScreenLayout layout)
    {
        // As a paint stroke, it stops at the edge of the view; a fast drag draws the line between two positions.
        var pixels = _session.Document.Pixels;
        var (column, row, columns, rows) = _drawing.VisibleCells(layout.View, CellSizeNow(), 1, 1, pixels.Width, pixels.Height);
        var (x, y) = PixelUnder(mouse, layout);
        var to = (Math.Clamp(x, column, column + columns - 1), Math.Clamp(y, row, row + rows - 1));
        StrokePixels(CellLine.Between(_lastPixel, to));
        _lastPixel = to;
    }

    private void StrokePixels(IEnumerable<(int X, int Y)> pixels) =>
        _strokeChanged |= _session.DrawPixels(pixels, _stroke == Stroke.RubPixels ? null : _session.PixelColor, checkpoint: !_strokeChanged);

    private void StartPan(MouseEvent mouse)
    {
        _stroke = Stroke.Pan;
        _panStartPixel = (mouse.PixelX, mouse.PixelY, _drawing.ScrollX, _drawing.ScrollY);
    }

    private void PressInPixelPanel(MouseEvent mouse, ScreenLayout layout)
    {
        if (layout.PixelToolAt(mouse.Column, mouse.Row) is { } tool)
        {
            Execute($"pixels {tool.ToString().ToLowerInvariant()}");
        }
        else if (layout.IsStamp(mouse.Column, mouse.Row))
        {
            PressButtonRow(ActionButton.Stamp);
        }
        else if (layout.IsPixelsShown(mouse.Column, mouse.Row))
        {
            Execute(_session.Document.PixelsVisible ? "pixels hide" : "pixels show");
        }
        else if (layout.IsClearPixels(mouse.Column, mouse.Row))
        {
            Execute("pixels clear");
        }
        else
        {
            PressInPalette(mouse, layout);
        }
    }

    private void PixelsCommand(string[] args)
    {
        const string usage = "pixels pencil|erase|fill|pick, pixels show|hide|clear, or pixels color <#rrggbb>";
        switch (Arg(args, 0, usage).ToLowerInvariant())
        {
            case "show":
                _session.ShowPixels(true);
                Say("Pixels shown.");
                break;
            case "hide":
                _session.ShowPixels(false);
                Say("Pixels hidden, also in exports.");
                break;
            case "clear":
                Say(_session.ClearPixels() ? "All pixels cleared. Ctrl+Z brings them back." : "There are no pixels.");
                break;
            case "color":
                _session.SetPixelColor(HexArgument(Arg(args, 1, usage)));
                Say($"Pixel color {ColorMath.ToHex(_session.PixelColor)}.");
                break;
            case "pencil":
                UsePixelTool(PixelTool.Pencil, "Pencil: drag to draw pixels over the tiles.");
                break;
            case "erase":
                UsePixelTool(PixelTool.Erase, "Erase: drag over pixels to show the tiles again.");
                break;
            case "fill":
                UsePixelTool(PixelTool.Fill, "Fill: click inside a closed line of pixels to fill it.");
                break;
            case "pick":
                UsePixelTool(PixelTool.Pick, "Pick: click a color in the drawing to draw with it.");
                break;
            default:
                throw new FormatException($"Usage: {usage}.");
        }
    }

    private void UsePixelTool(PixelTool tool, string message)
    {
        SwitchTab(PanelTab.Pixel);
        _pixelTool = tool;
        _stamp = null;
        _stampShown = null;
        Say(message);
    }

    private void DrawPixelPanel(ScreenLayout layout)
    {
        var document = _session.Document;
        var x0 = layout.PanelLeft;
        var heading = new CellStyle(UiColors.Accent, UiColors.Panel);
        var dim = new CellStyle(UiColors.Dim, UiColors.Panel);
        canvas.Write(x0, layout.PixelHeadingRow, "Pixels", heading);
        canvas.Write(x0 + 7, layout.PixelHeadingRow, "over the tiles", dim);
        foreach (var tool in Enum.GetValues<PixelTool>())
        {
            var (column, row, _) = layout.PixelToolCell(tool);
            canvas.Write(column, row, $" {tool} ", tool == _pixelTool && _stamp is null ? UiColors.ButtonActive : UiColors.Button);
        }

        canvas.Write(layout.StampColumn, layout.StampRow, " Stamp ", _stamp is not null ? UiColors.ButtonActive : UiColors.Button);
        canvas.Write(x0, layout.PixelLayerRow, document.PixelsVisible ? "[x] show" : "[ ] show", document.PixelsVisible ? UiColors.Normal : dim);
        canvas.Write(layout.ClearPixelsColumn, layout.PixelLayerRow, " Clear pixels ", document.Pixels.IsEmpty ? UiColors.ButtonDim : UiColors.Button);
        DrawPalette(layout);

        // The canvas slot after the palette's, which the Tiles tab uses for the canvas color, has the pixel color here.
        var color = ColorMath.ToHex(_session.PixelColor);
        canvas.Write(x0, layout.PixelColorRow, "Color", UiColors.Normal);
        canvas.Write(x0 + 6, layout.PixelColorRow, "   ", new CellStyle(UiColors.Text, CellColor.FromIndex((byte)_canvasSlot)));
        canvas.Write(x0 + 10, layout.PixelColorRow, _session.OtherPixelColor is null ? color : $"{color} picked", dim);
        DrawHints(layout, layout.PixelHintsTop, _stamp is null ? _pixelHints : _stampHints);
    }
}
