using System.Globalization;
using AsciiCanvas;

namespace TilesetMonk.App;

// The Out tab: a frame over the drawing that crops what is exported. The view shows the drawing, dark outside the frame.
public sealed partial class MonkApp
{
    private static readonly string[] _outHints =
    [
        "Drag: move the frame",
        "Arrows: move one pixel",
        "Shift+arrows: move ten",
        "M or Ctrl+L drag scroll",
        "Ctrl+wheel zoom",
    ];

    // Sizes that the < and > buttons go round; any other is typed.
    private static readonly (int Width, int Height, string Name)[] _outSizes =
    [
        (1280, 640, "Social image"),
        (1200, 630, "Link preview"),
        (1920, 1080, "Full HD"),
        (1080, 1080, "Square"),
        (1500, 500, "Banner"),
    ];

    // Who made the pictures: written into exported files, and kept in the data folder (MakerFile).
    private string? _author;
    private string? _copyright;
    private string? _makerFile;

    private static readonly string[] _outTextLabels = ["Title", "Author", "Copyright"];

    // See-through lines through the middle of the frame, to center it on a part of the drawing. Only on screen, never exported.
    private bool _centerLines = true;

    // The frame's corner and the tile pixel under the pointer when a drag began.
    private ((int X, int Y) Corner, (double X, double Y) Pointer) _frameDrag;

    // The most pixels of that picture: as many as a 4K screen has.
    private const long MaxFramedPixels = 3840 * 2160;

    // The picture of the drawing with the frame, kept while nothing in it changes; _imageVersion counts the changes of the drawing's.
    private (object Key, CanvasPicture Picture)? _framedPicture;
    private int _imageVersion;

    private void PressInOutView(MouseEvent mouse, ScreenLayout layout)
    {
        if (mouse.Button == MouseButton.Middle
            || (mouse.Button == MouseButton.Left && (mouse.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0))
        {
            StartPan(mouse);
        }
        else if (mouse.Button == MouseButton.Left)
        {
            _stroke = Stroke.Frame;
            _frameDrag = ((_session.Frame.X, _session.Frame.Y), _drawing.TilePixelAt(mouse.PixelX, mouse.PixelY, layout.View, CellSizeNow()));
        }
    }

    private void DragFrame(MouseEvent mouse, ScreenLayout layout)
    {
        var (x, y) = _drawing.TilePixelAt(mouse.PixelX, mouse.PixelY, layout.View, CellSizeNow());
        MoveFrameTo(
            _frameDrag.Corner.X + (int)Math.Round(x - _frameDrag.Pointer.X),
            _frameDrag.Corner.Y + (int)Math.Round(y - _frameDrag.Pointer.Y));
    }

    private void MoveFrameTo(int x, int y)
    {
        const int far = ExportOptions.MaxCorner;
        _session.SetFrame(_session.Frame with { X = Math.Clamp(x, -far, far), Y = Math.Clamp(y, -far, far) });
        Say(string.Create(CultureInfo.InvariantCulture, $"Frame at {_session.Frame.X},{_session.Frame.Y}."));
    }

    private bool HandleOutKey(Key key, bool shift)
    {
        var step = shift ? 10 : 1;
        var (x, y) = key switch
        {
            Key.Left => (-step, 0),
            Key.Right => (step, 0),
            Key.Up => (0, -step),
            Key.Down => (0, step),
            _ => (0, 0),
        };
        if ((x, y) == (0, 0))
        {
            return false;
        }

        MoveFrameTo(_session.Frame.X + x, _session.Frame.Y + y);
        return true;
    }

    private void PressInOutPanel(MouseEvent mouse, ScreenLayout layout)
    {
        var (column, row) = (mouse.Column, mouse.Row);
        var frame = _session.Frame;
        if (layout.OutSizeButtonAt(column, row) is { } step)
        {
            if (step == 0)
            {
                _commandLine.SetText(string.Create(CultureInfo.InvariantCulture, $"out size {frame.Width}x{frame.Height}"));
                Say("Type the size in pixels, and press Enter.");
                return;
            }

            // A size of one's own is before the first of the list.
            var at = Array.FindIndex(_outSizes, size => (size.Width, size.Height) == (frame.Width, frame.Height));
            var next = _outSizes[at < 0 ? step > 0 ? 0 : _outSizes.Length - 1 : (at + step + _outSizes.Length) % _outSizes.Length];
            Execute(string.Create(CultureInfo.InvariantCulture, $"out size {next.Width}x{next.Height}"));
        }
        else if (layout.OutScaleButtonAt(column, row) is { } scaleStep)
        {
            Execute(string.Create(CultureInfo.InvariantCulture, $"out scale {Math.Clamp(frame.Scale + scaleStep, 1, ExportOptions.MaxPixelSize)}"));
        }
        else if (layout.IsOutCenter(column, row))
        {
            Execute("out center");
        }
        else if (layout.IsOutLines(column, row))
        {
            Execute(_centerLines ? "out lines off" : "out lines on");
        }
        else if (layout.OutStyleAt(column, row) is { } style)
        {
            Execute($"out style {style.ToString().ToLowerInvariant()}");
        }
        else if (layout.IsOutEdge(column, row))
        {
            _commandLine.SetText($"out edge {(frame.EdgeColor is null ? ColorMath.ToHex(frame.EdgeOf(_session.Document)) : "auto")}");
            Say("The color where the frame reaches past the drawing: #rrggbb, or auto.");
        }
        else if (layout.OutTextAt(column, row) is { } field)
        {
            var name = _outTextLabels[field].ToLowerInvariant();
            _commandLine.SetText($"metadata {name} {OutTexts()[field]}");
            Say($"Type the {name} and press Enter; without a text it is removed. Anyone with the exported file can read it.");
        }
        else if (layout.OutExportAt(column, row) is { } button)
        {
            PressButtonRow(button);
        }
    }

    private void OutCommand(ParsedCommand parsed)
    {
        const string usage = "out <file.png|file.svg>, out size <WxH>, out scale <n>, out at <x,y>, out center, out lines on|off, out style square|gap|rounded, or out edge <#rrggbb>|auto";
        var args = parsed.Arguments;
        var file = args.Count > 0 ? parsed.Text(0).Trim() : throw new FormatException($"Usage: {usage}.");
        if (file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
        {
            // Also a file with a name that starts as a setting (size big.png).
            ExportTo(ParsedCommand.ExpandPath(file), _session.Frame.ToOptions(Metadata()));
            return;
        }

        // A value may be typed with spaces in it (1280 x 640).
        var what = args[0].ToLowerInvariant();
        var value = string.Concat(args.Skip(1));
        var frame = _session.Frame;
        switch (what)
        {
            case "size" when value.Length > 0:
                var (width, height) = SizeArgument(value);
                _session.SetFrame(frame.Resized(width, height, frame.Scale));
                break;
            case "scale" when value.Length > 0:
                _session.SetFrame(frame.Resized(frame.Width, frame.Height, Number(value, 1, ExportOptions.MaxPixelSize)));
                break;
            case "at" when value.Length > 0:
                var (x, y) = CornerArgument(value);
                _session.SetFrame(frame with { X = x, Y = y });
                break;
            case "lines" when value.Length > 0:
                _centerLines = value.ToLowerInvariant() switch
                {
                    "on" => true,
                    "off" => false,
                    _ => throw new FormatException("Usage: out lines on|off."),
                };
                SwitchTab(PanelTab.Out);
                Say(_centerLines ? "Center lines on; they are not exported." : "Center lines off.");
                return;
            case "center" when args.Count == 1:
                _session.CenterFrame();
                break;
            case "style" when value.Length > 0:
                _session.SetFrame(frame with { Style = StyleArgument(value) });
                break;
            case "edge" when value.Length > 0:
                _session.SetFrame(frame with { EdgeColor = value.Equals("auto", StringComparison.OrdinalIgnoreCase) ? null : HexArgument(value) });
                break;
            default:
                throw new FormatException(what switch
                {
                    "size" => "Usage: out size <WxH>, such as out size 1280x640.",
                    "scale" => "Usage: out scale <n>: the output pixels for each tile pixel.",
                    "at" => "Usage: out at <x,y>: the corner of the frame in tile pixels, such as out at 12,30.",
                    "center" => "Usage: out center.",
                    "lines" => "Usage: out lines on|off.",
                    "style" => "Usage: out style square|gap|rounded.",
                    "edge" => "Usage: out edge <#rrggbb>|auto.",
                    _ => "Export to a .svg or .png file: out <file>.",
                });
        }

        SwitchTab(PanelTab.Out);
        Say(DescribeFrame());
    }

    // The first characters of a text, without half an emoji at the end.
    private static string Cut(string text, int length) => text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)];

    private string?[] OutTexts() => [_session.Title, _author, _copyright];

    // The texts written into exported files; the program is always there.
    private ExportMetadata Metadata() => new()
    {
        Software = $"Tileset Monk {_version}",
        Title = _session.Title,
        Author = _author,
        Copyright = _copyright,
    };

    private void MetadataCommand(ParsedCommand parsed)
    {
        const string usage = "metadata, metadata title|author|copyright [<text>], or metadata clear";
        if (parsed.Count > 0)
        {
            var text = parsed.TextAsTyped(1);
            if (text.Length > 0 && !ExportMetadata.IsValid(text))
            {
                throw new FormatException($"A text is one line of at most {ExportMetadata.MaxLength} characters.");
            }

            var value = text.Length == 0 ? null : text;
            switch (parsed.Arguments[0].ToLowerInvariant())
            {
                case "title":
                    _session.SetTitle(value);
                    break;
                case "author":
                    SetMaker(value, _copyright);
                    break;
                case "copyright":
                    SetMaker(_author, value);
                    break;
                case "clear" when value is null:
                    _session.SetTitle(null);
                    SetMaker(null, null);
                    break;
                default:
                    throw new FormatException($"Usage: {usage}.");
            }
        }

        var metadata = Metadata();
        Say($"In exported files: {metadata.Software}; title: {metadata.Title ?? "none"}; author: {metadata.Author ?? "none"}; copyright: {metadata.Copyright ?? "none"}.");
    }

    private void SetMaker(string? author, string? copyright)
    {
        (_author, _copyright) = (author, copyright);
        if (_makerFile is not null)
        {
            MakerFile.Write(_makerFile, author, copyright);
        }
    }

    private string DescribeFrame()
    {
        var frame = _session.Frame;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Frame {frame.Width} x {frame.Height} at scale {frame.Scale}, corner at {frame.X},{frame.Y}, {frame.Style.ToString().ToLowerInvariant()} pixels.");
    }

    private void DrawOutPanel(ScreenLayout layout)
    {
        var frame = _session.Frame;
        var tiles = _session.Document.Tileset;
        var x0 = layout.PanelLeft;
        var heading = new CellStyle(UiColors.Accent, UiColors.Panel);
        var dim = new CellStyle(UiColors.Dim, UiColors.Panel);
        var text = UiColors.Normal;
        canvas.Write(x0, layout.OutHeadingRow, "Output", heading);
        canvas.Write(x0 + 7, layout.OutHeadingRow, "what is exported", dim);
        canvas.Write(x0, layout.OutSizeRow, " < ", UiColors.Button);
        canvas.Write(layout.OutSizeColumn, layout.OutSizeRow, string.Create(CultureInfo.InvariantCulture, $" {frame.Width}x{frame.Height} ").PadRight(13), UiColors.Button);
        canvas.Write(layout.OutNextSizeColumn, layout.OutSizeRow, " > ", UiColors.Button);
        canvas.Write(x0, layout.OutSizeRow + 1, Array.Find(_outSizes, size => (size.Width, size.Height) == (frame.Width, frame.Height)).Name ?? "Own size", dim);

        DrawStepper(layout, layout.OutScaleRow, "Scale", frame.Scale.ToString(CultureInfo.InvariantCulture), text);
        canvas.Write(
            x0,
            layout.OutScaleRow + 1,
            string.Create(CultureInfo.InvariantCulture, $"covers {frame.TilePixelsWide / tiles.Width:0.#} x {frame.TilePixelsHigh / tiles.Height:0.#} tiles"),
            dim);

        canvas.Write(x0, layout.OutPlaceRow, string.Create(CultureInfo.InvariantCulture, $"At {frame.X},{frame.Y}"), text);
        canvas.Write(layout.OutCenterColumn, layout.OutPlaceRow, " Center ", UiColors.Button);
        canvas.Write(x0, layout.OutPlaceRow + 1, _centerLines ? "[x] center lines" : "[ ] center lines", _centerLines ? text : dim);
        foreach (var style in Enum.GetValues<PixelStyle>())
        {
            canvas.Write(layout.OutStyleCell(style).Column, layout.OutStyleRow, $" {style} ", style == frame.Style ? UiColors.ButtonActive : UiColors.Button);
        }

        // The canvas slot after the palette's has the edge color here.
        canvas.Write(x0, layout.OutEdgeRow, "Edge", text);
        canvas.Write(x0 + 5, layout.OutEdgeRow, "   ", new CellStyle(UiColors.Text, CellColor.FromIndex((byte)_canvasSlot)));
        canvas.Write(x0 + 9, layout.OutEdgeRow, ColorMath.ToHex(frame.EdgeOf(_session.Document)) + (frame.EdgeColor is null ? " auto" : string.Empty), dim);

        canvas.Write(x0, layout.OutTextsHeadingRow, "Metadata", heading);
        canvas.Write(x0 + 9, layout.OutTextsHeadingRow, "for all to read", dim);
        var texts = OutTexts();
        for (var i = 0; i < texts.Length; i++)
        {
            const int room = 16;
            var shown = texts[i] ?? "none";
            canvas.Write(x0, layout.OutTextRow(i), _outTextLabels[i], text);
            canvas.Write(
                layout.OutTextColumn,
                layout.OutTextRow(i),
                $" {(shown.Length > room - 2 ? Cut(shown, room - 3) + "\u2026" : shown)} ".PadRight(room),
                texts[i] is null ? UiColors.ButtonDim : UiColors.Button);
        }

        canvas.Write(x0, layout.OutTextRow(texts.Length), $"Tileset Monk {_version}", dim);
        canvas.Write(x0, layout.OutExportRow, " Export PNG ", UiColors.ButtonActive);
        canvas.Write(layout.OutSvgColumn, layout.OutExportRow, " Export SVG ", UiColors.ButtonActive);
        DrawHints(layout, layout.OutHintsTop, _outHints);
    }

    // Where the view can scroll in the Out tab, in tile pixels: as far around the drawing as the frame can go. It does not depend on
    // where the frame is, so the view stays still while the frame is dragged.
    private (double Left, double Top, double Right, double Bottom) OutScrollArea()
    {
        var frame = _session.Frame;
        var pixels = _session.Document.Pixels;
        var view = Layout.View;
        var cell = CellSizeNow();
        return (
            -frame.TilePixelsWide,
            -frame.TilePixelsHigh,
            Math.Max(pixels.Width + frame.TilePixelsWide, view.Width * cell.Width / _drawing.Zoom),
            Math.Max(pixels.Height + frame.TilePixelsHigh, view.Height * cell.Height / _drawing.Zoom));
    }

    // The drawing and the frame, in tile pixels, with room for the line around it.
    private (double Left, double Top, double Right, double Bottom) OutBounds()
    {
        var frame = _session.Frame;
        var pixels = _session.Document.Pixels;
        var room = 1 + (4 / _drawing.Zoom);
        return (
            Math.Min(0, frame.X - room),
            Math.Min(0, frame.Y - room),
            Math.Max(pixels.Width, frame.X + frame.TilePixelsWide + room),
            Math.Max(pixels.Height, frame.Y + frame.TilePixelsHigh + room));
    }

    // The picture of the drawing with the frame over it: the part in view.
    private PictureLayer LayerWithFrame(DocumentImage image, CellRect view)
    {
        var frame = _session.Frame;
        var document = _session.Document;
        var cell = CellSizeNow();

        // As many picture pixels a tile pixel as the zoom gives, so the lines are thin, whatever the drawing's picture has.
        var enlarge = Math.Max(1, (int)(_drawing.Zoom / image.PixelSize));
        var scale = image.PixelSize * enlarge;
        var bounds = OutBounds();
        var left = (int)Math.Floor(Math.Max(_drawing.ScrollX, bounds.Left));
        var top = (int)Math.Floor(Math.Max(_drawing.ScrollY, bounds.Top));
        var right = (int)Math.Ceiling(Math.Min(_drawing.ScrollX + (view.Width * cell.Width / _drawing.Zoom), bounds.Right));
        var bottom = (int)Math.Ceiling(Math.Min(_drawing.ScrollY + (view.Height * cell.Height / _drawing.Zoom), bounds.Bottom));
        var area = (
            left * scale,
            top * scale,
            Math.Clamp((right - left) * scale, 1, CanvasPicture.MaxSize),
            Math.Clamp((bottom - top) * scale, 1, CanvasPicture.MaxSize));
        var frameAt = (
            frame.X * scale,
            frame.Y * scale,
            (int)Math.Round(frame.TilePixelsWide * scale),
            (int)Math.Round(frame.TilePixelsHigh * scale));

        // A huge area zoomed far out has many pixels for each on the screen: some are left out, so a drag of the frame stays quick.
        var shrink = 1;
        while ((long)area.Item3 * area.Item4 / ((long)shrink * shrink) > MaxFramedPixels)
        {
            shrink++;
        }

        var line = Math.Max(shrink, (int)Math.Round(2 * scale / _drawing.Zoom));
        var edge = frame.EdgeOf(document);
        object key = (_imageVersion, enlarge, area, shrink, frameAt, (line, _centerLines, edge));
        if (_framedPicture is not { } framed || !framed.Key.Equals(key))
        {
            var size = image.PixelSize;
            var drawingAt = (image.Cells.Column * document.Tileset.Width * size, image.Cells.Row * document.Tileset.Height * size, image.Width, image.Height);
            var pixels = FramedPicture.Make(
                image.Pixels, drawingAt, enlarge, area, shrink, frameAt, line, _centerLines, (edge, UiColors.Values[UiColors.VoidOffset], UiColors.Values[UiColors.AccentOffset]));
            var (width, height) = FramedPicture.SizeOf(area, shrink);
            framed = (key, new CanvasPicture(width, height, pixels));
            _framedPicture = framed;
        }

        return new PictureLayer(
            framed.Picture, view, _drawing.Zoom * shrink / scale, (_drawing.ScrollX - left) * scale / shrink, (_drawing.ScrollY - top) * scale / shrink);
    }
}
