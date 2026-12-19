using System.Globalization;
using AsciiCanvas;

namespace TilesetMonk.App;

// The drawing in the view: a picture of the document (DocumentImage) under the view's cells, with a separate zoom
// and scroll (DrawingView), so the panel, the buttons and the command line keep their size whatever the zoom.
public sealed partial class MonkApp
{
    // A picture of the whole document up to this many pixels; a larger one is made of the cells in view, with room around them.
    private const long WholePictureLimit = 8L * 1024 * 1024;

    private DrawingView _drawing = new(1);

    // False until the user zooms: the zoom then follows the default, which is fixed once the host has told the cell size.
    private bool _zoomChosen;
    private double _defaultZoom;

    // The picture of the document, what it was made for, and the last picture given to the canvas.
    private DocumentImage? _image;
    private (int Columns, int Rows, int TileWidth, int TileHeight, int PixelSize) _imageKey;
    private CanvasPicture? _picture;

    // The colors and outline last shown (ShownLook) and what they were made from.
    private ((Palette, TileOutline, ColorEditorTarget?, int?, uint?, uint?) Key, (Palette Palette, TileOutline Outline) Look)? _shownLook;

    // Where a scroll with the mouse started, in screen pixels, and the scroll then.
    private (double X, double Y, double ScrollX, double ScrollY) _panStartPixel;

    private CellSize CellSizeNow()
    {
        // Before the first frame the host has not told the size: an estimate from the font size.
        var size = canvas.CellSize;
        return size is { Width: > 0, Height: > 0 } ? size : new CellSize(canvas.FontSize * 0.6, canvas.FontSize * 1.2);
    }

    // What the view can show, in tile pixels: the samples in the Pre tab (their grid can differ from the document's), the document
    // with the frame in the Out tab, else the document.
    private (double Left, double Top, double Right, double Bottom) DrawingArea()
    {
        if (_tab == PanelTab.Pre && _previewSamples is { } samples)
        {
            return (0, 0, samples.Width, samples.Height);
        }

        return _tab == PanelTab.Out ? OutBounds() : (0, 0, _session.Document.Pixels.Width, _session.Document.Pixels.Height);
    }

    // A cell's height for a tile's height, the size of the tiles in the panel; fixed at the first cell size the
    // host tells, so a change of the interface size (ui size) leaves the drawing as it is.
    private double DefaultZoom()
    {
        if (_defaultZoom > 0)
        {
            return _defaultZoom;
        }

        var zoom = DrawingView.DefaultZoom(CellSizeNow(), _session.Document.Tileset.Height);
        if (canvas.CellSize.Height > 0)
        {
            _defaultZoom = zoom;
        }

        return zoom;
    }

    // A very large drawing cannot be zoomed out so far that the cells in view are too many for one picture.
    private double SmallestZoom()
    {
        var document = _session.Document;
        return DrawingView.SmallestZoom(Layout.View, CellSizeNow(), document.Tileset, document.Columns, document.Rows);
    }

    private void ClampDrawing()
    {
        if (!_zoomChosen)
        {
            _drawing = _drawing with { Zoom = DefaultZoom() };
        }

        _drawing = (_drawing with { Zoom = Math.Max(_drawing.Zoom, SmallestZoom()) })
            .Clamped(Layout.View, CellSizeNow(), _tab == PanelTab.Out ? OutScrollArea() : DrawingArea());
    }

    // The view's cells are left for the picture (their background is the canvas's default, so the host does not paint them), and
    // the picture of the document goes under them, with any color being chosen shown in it.
    private void DrawDrawing(ScreenLayout layout, ColorEditor? editor)
    {
        var document = _session.Document;
        var tiles = document.Tileset;
        var view = layout.View;
        canvas.Fill(view, ' ', new CellStyle(UiColors.Dim, UiColors.Void));
        var (palette, outline) = ShownLook(document, editor);

        // With the outline, the picture needs pixels to show it: as many as the zoom gives a tile pixel on the screen, up to the
        // size that shows the outline as thick as in the export.
        var pixelSize = outline.Visible
            ? Math.Min(DocumentImage.PixelSizeForOutline(outline.Width), Math.Max(1, (int)Math.Ceiling(_drawing.Zoom)))
            : 1;
        var cell = CellSizeNow();
        var visible = _drawing.VisibleCells(view, cell, tiles.Width, tiles.Height, document.Columns, document.Rows);
        // The whole document only when it fits in a picture at this pixel size, so a document too wide for one does not make a
        // new picture of the cells in view at every draw.
        var whole = (long)document.Columns * tiles.Width * pixelSize * document.Rows * tiles.Height * pixelSize <= WholePictureLimit
            && DocumentImage.PixelSizeFor(document.Columns, document.Rows, tiles, pixelSize) == pixelSize;
        var key = (document.Columns, document.Rows, tiles.Width, tiles.Height, pixelSize);
        if (_image is null || _imageKey != key || !Holds(_image.Cells, whole ? (0, 0, document.Columns, document.Rows) : visible))
        {
            var cells = whole ? (0, 0, document.Columns, document.Rows) : AroundView(visible, document.Columns, document.Rows);
            var size = DocumentImage.PixelSizeFor(cells.Columns, cells.Rows, tiles, pixelSize);
            if (size == 0)
            {
                cells = visible;
                size = Math.Max(1, DocumentImage.PixelSizeFor(cells.Columns, cells.Rows, tiles, pixelSize));
            }

            _image = new DocumentImage(document, size, cells);
            _imageKey = key;
            _picture = null;
        }

        if (_image.Update(document, palette, outline, LayerWithStamp()) || _picture is null)
        {
            _imageVersion++;
            _picture = new CanvasPicture(_image.Width, _image.Height, _image.Pixels);
        }

        if (_tab == PanelTab.Out)
        {
            canvas.PictureLayer = LayerWithFrame(_image, view);
            return;
        }

        var (column, row, _, _) = _image.Cells;
        var scale = _image.PixelSize;
        canvas.PictureLayer = new PictureLayer(
            _picture,
            view,
            _drawing.Zoom / scale,
            (_drawing.ScrollX - (column * tiles.Width)) * scale,
            (_drawing.ScrollY - (row * tiles.Height)) * scale);
    }

    private static bool Holds((int Column, int Row, int Columns, int Rows) outer, (int Column, int Row, int Columns, int Rows) inner) =>
        inner.Column >= outer.Column && inner.Row >= outer.Row
        && inner.Column + inner.Columns <= outer.Column + outer.Columns && inner.Row + inner.Rows <= outer.Row + outer.Rows;

    // The cells in view with as many again around them (half each side), so a scroll does not make a new picture at once.
    private static (int Column, int Row, int Columns, int Rows) AroundView((int Column, int Row, int Columns, int Rows) visible, int columns, int rows)
    {
        var first = Math.Max(0, visible.Column - (visible.Columns / 2));
        var firstRow = Math.Max(0, visible.Row - (visible.Rows / 2));
        var last = Math.Min(columns, visible.Column + visible.Columns + (visible.Columns / 2));
        var lastRow = Math.Min(rows, visible.Row + visible.Rows + (visible.Rows / 2));
        return (first, firstRow, last - first, lastRow - firstRow);
    }

    // The colors and the outline to show: the document's, with a color being chosen in the editor tried in them. For the canvas
    // color, every document color equal to the old one shows the new one.
    private (Palette Palette, TileOutline Outline) ShownLook(TileDocument document, ColorEditor? editor)
    {
        // The same color chosen gives the same palette object, so the picture is not drawn again at every pointer move.
        var key = (document.Palette, document.Outline, editor?.Target, editor?.Index, editor?.Original, editor?.Current);
        if (_shownLook is { } shown && shown.Key == key)
        {
            return shown.Look;
        }

        var look = MakeShownLook(document, editor);
        _shownLook = (key, look);
        return look;
    }

    private (Palette Palette, TileOutline Outline) MakeShownLook(TileDocument document, ColorEditor? editor)
    {
        var palette = document.Palette;
        var outline = document.Outline;
        switch (editor?.Target)
        {
            case ColorEditorTarget.PaletteColor:
                palette = _session.DocumentPaletteWith(editor.Index, editor.Current);
                break;
            case ColorEditorTarget.Outline:
                outline = outline with { Visible = true, Color = editor.Current };
                break;
            case ColorEditorTarget.Canvas:
                for (var i = 0; i < palette.Count; i++)
                {
                    if (palette[i] == editor.Original)
                    {
                        palette = palette.With(i, editor.Current);
                    }
                }

                break;
        }

        return (palette, outline);
    }

    // zoom in|out|reset|fit|<n>: n is screen pixels a tile pixel. In and out keep the point under the mouse (or the view's middle) in place.
    private void ZoomDrawing(string how, (double X, double Y)? around = null)
    {
        var layout = Layout;
        var view = layout.View;
        var cell = CellSizeNow();
        var point = around ?? ((view.X + (view.Width / 2.0)) * cell.Width, (view.Y + (view.Height / 2.0)) * cell.Height);

        // Limited here, so the point stays in place at the smallest zoom too.
        DrawingView ZoomedTo(double zoom) => _drawing.ZoomedAround(Math.Max(zoom, SmallestZoom()), point.Item1, point.Item2, view, cell);

        switch (how.ToLowerInvariant())
        {
            case "in" or "+":
                _drawing = ZoomedTo(_drawing.Zoom * DrawingView.Step);
                _zoomChosen = true;
                break;
            case "out" or "-":
                _drawing = ZoomedTo(_drawing.Zoom / DrawingView.Step);
                _zoomChosen = true;
                break;
            case "reset":
                _drawing = ZoomedTo(DefaultZoom());
                _zoomChosen = false;
                break;
            case "fit":
                var (left, top, right, bottom) = DrawingArea();
                _drawing = DrawingView.Fit(view, cell, right - left, bottom - top) with { ScrollX = left, ScrollY = top };
                _zoomChosen = true;
                break;
            default:
                if (!ParsedCommand.TryParseDecimal(how, out var zoom) || zoom is < DrawingView.MinZoom or > DrawingView.MaxZoom)
                {
                    throw new FormatException(string.Create(
                        CultureInfo.InvariantCulture,
                        $"Usage: zoom in|out|reset|fit|<n>, with n screen pixels a tile pixel, {DrawingView.MinZoom} to {DrawingView.MaxZoom}."));
                }

                _drawing = ZoomedTo(zoom);
                _zoomChosen = true;
                break;
        }

        ClampDrawing();
        Say(string.Create(CultureInfo.InvariantCulture, $"Zoom {_drawing.Zoom:0.##}: a tile pixel is {_drawing.Zoom:0.##} screen pixels."));
    }

    // ui size in|out|reset|<size>: the font size of the whole screen; the window keeps its size and holds more or fewer cells.
    private void UiSize(string[] args)
    {
        const string usage = "ui size in|out|reset|<size>, with a size from 6 to 72";
        var how = Arg(args, 1, usage);
        if (!Arg(args, 0, usage).Equals("size", StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException($"Usage: {usage}.");
        }

        var size = how.ToLowerInvariant() switch
        {
            "in" or "+" => ZoomSteps.Next(canvas.FontSize, zoomIn: true),
            "out" or "-" => ZoomSteps.Next(canvas.FontSize, zoomIn: false),
            "reset" => _startFontSize,
            _ => ParsedCommand.TryParseDecimal(how, out var value) && value is >= ZoomSteps.Smallest and <= ZoomSteps.Largest
                ? value
                : throw new FormatException($"Usage: {usage}."),
        };

        // The resize that follows redraws the screen.
        canvas.FontSize = size;
        Say(string.Create(CultureInfo.InvariantCulture, $"Interface size {size:0.#}; the drawing keeps its zoom."));
    }

    private void PressZoomButton(int button) => Execute(button switch { -1 => "zoom out", 1 => "zoom in", _ => "zoom fit" });
}
