using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>
/// The app: reads input from the canvas, changes the <see cref="Session"/>, and redraws. Input handling is here; commands are in
/// <c>MonkApp.Commands.cs</c> and drawing in <c>MonkApp.Drawing.cs</c>.
/// </summary>
internal sealed partial class MonkApp(CellCanvas canvas, string? startFile)
{
    private readonly Session _session = new();
    private readonly CommandLine _commandLine = new();

    private double _startFontSize;
    private int _viewX;
    private int _viewY;
    private int? _editingTile;
    private bool _showHelp;
    private bool _appearanceChanged = true;
    private (int Column, int Row)? _hover;
    private string _message = "Type 'help' or press F1. Start with: open <picture>";
    private bool _messageIsError;

    private Stroke _stroke;
    private bool _strokeChanged;
    private bool _strokeValue;
    private (int Column, int Row, int ViewX, int ViewY) _panStart;
    private (int X, int Y) _lastPaint;

    private enum Stroke
    {
        None,
        Paint,
        Pixels,
        Pan,
    }

    private ScreenLayout Layout =>
        new(canvas.Columns, canvas.Rows, _session.Document.Tileset.Count, _session.Document.Palette.Count);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        _session.AppearanceChanged += () => _appearanceChanged = true;
        canvas.CursorShape = CursorShape.Bar;
        _startFontSize = canvas.FontSize;
        if (startFile is not null)
        {
            Execute($"open \"{startFile}\"");
        }

        Draw();
        while (true)
        {
            var input = await canvas.Input.ReadAsync(cancellationToken).ConfigureAwait(false);

            // Handle everything waiting (a fast mouse drag sends many moves) before drawing once.
            var keepRunning = Handle(input);
            while (keepRunning && canvas.Input.TryRead(out var more))
            {
                keepRunning = Handle(more);
            }

            if (!keepRunning)
            {
                canvas.Exit();
                return;
            }

            Draw();
        }
    }

    /// <returns>False when the app should end.</returns>
    private bool Handle(InputEvent input)
    {
        switch (input)
        {
            case KeyEvent key:
                return HandleKey(key);
            case TextEvent text:
                _commandLine.Insert(text.Text);
                break;
            case PasteEvent paste:
                _commandLine.Insert(paste.Text);
                break;
            case MouseEvent mouse:
                HandleMouse(mouse);
                break;
        }

        return true;
    }

    private bool HandleKey(KeyEvent key)
    {
        var command = (key.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
        var shift = (key.Modifiers & KeyModifiers.Shift) != 0;
        if (command)
        {
            switch (key.Key)
            {
                case Key.Z when shift:
                case Key.Y:
                    return Execute("redo");
                case Key.Z:
                    return Execute("undo");
                case Key.OemPlus or Key.Add:
                    return Execute("zoom in");
                case Key.OemMinus or Key.Subtract:
                    return Execute("zoom out");
                case Key.D0 or Key.NumPad0:
                    return Execute("zoom reset");
                case Key.S:
                    return Execute("save");
                case Key.Left:
                    ScrollBy(shift ? -10 : -1, 0);
                    break;
                case Key.Right:
                    ScrollBy(shift ? 10 : 1, 0);
                    break;
                case Key.Up:
                    ScrollBy(0, shift ? -10 : -1);
                    break;
                case Key.Down:
                    ScrollBy(0, shift ? 10 : 1);
                    break;
            }

            return true;
        }

        switch (key.Key)
        {
            case Key.Enter:
                return Execute(_commandLine.Submit());
            case Key.Escape:
                if (_showHelp)
                {
                    _showHelp = false;
                }
                else if (_editingTile is not null)
                {
                    return Execute("done");
                }
                else
                {
                    _commandLine.Clear();
                }

                break;
            case Key.F1:
                _showHelp = !_showHelp;
                break;
            case Key.Back:
                _commandLine.Backspace();
                break;
            case Key.Delete:
                _commandLine.Delete();
                break;
            case Key.Left:
                _commandLine.MoveCaret(-1);
                break;
            case Key.Right:
                _commandLine.MoveCaret(1);
                break;
            case Key.Home:
                _commandLine.Home();
                break;
            case Key.End:
                _commandLine.End();
                break;
            case Key.Up:
                _commandLine.Previous();
                break;
            case Key.Down:
                _commandLine.Next();
                break;
            case Key.PageUp:
                ScrollBy(0, -Math.Max(1, Layout.View.Height - 2));
                break;
            case Key.PageDown:
                ScrollBy(0, Math.Max(1, Layout.View.Height - 2));
                break;
        }

        return true;
    }

    private void HandleMouse(MouseEvent mouse)
    {
        var layout = Layout;
        var inView = layout.View.Contains(mouse.Column, mouse.Row);
        var docX = mouse.Column - layout.View.X + _viewX;
        var docY = mouse.Row - layout.View.Y + _viewY;
        _hover = inView && _editingTile is null ? (docX, docY) : null;

        switch (mouse.Action)
        {
            case MouseAction.Wheel when (mouse.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0:
                Execute(mouse.WheelDelta > 0 ? "zoom in" : "zoom out");
                break;
            case MouseAction.Wheel when inView && _editingTile is null:
                var step = -Math.Sign(mouse.WheelDelta) * 3;
                if ((mouse.Modifiers & KeyModifiers.Shift) != 0)
                {
                    ScrollBy(step, 0);
                }
                else
                {
                    ScrollBy(0, step);
                }

                break;
            case MouseAction.Press:
                _showHelp = false;
                if (inView)
                {
                    PressInView(mouse, layout, docX, docY);
                }
                else
                {
                    PressInPanel(mouse, layout);
                }

                break;
            case MouseAction.Move:
                DragTo(mouse, layout, docX, docY);
                break;
            case MouseAction.Release:
                _stroke = Stroke.None;
                break;
        }
    }

    private void PressInView(MouseEvent mouse, ScreenLayout layout, int docX, int docY)
    {
        if (_editingTile is { } tile)
        {
            var grid = layout.Editor(_session.Document.Tileset.Width, _session.Document.Tileset.Height);
            if (mouse.Button == MouseButton.Left && grid.PixelAt(mouse.Column, mouse.Row) is var (x, y))
            {
                // A stroke sets every pixel it touches to the opposite of the first one, like a paint program.
                _strokeValue = !_session.Document.Tileset[tile].Mask[x, y];
                _stroke = Stroke.Pixels;
                _strokeChanged = false;
                SetPixel(tile, x, y);
            }

            return;
        }

        switch (mouse.Button)
        {
            case MouseButton.Left:
                _stroke = Stroke.Paint;
                _strokeChanged = false;
                _lastPaint = (docX, docY);
                PaintAt(docX, docY);
                break;
            case MouseButton.Right:
                _session.Pick(docX, docY);
                break;
            case MouseButton.Middle:
                _stroke = Stroke.Pan;
                _panStart = (mouse.Column, mouse.Row, _viewX, _viewY);
                break;
        }
    }

    private void PressInPanel(MouseEvent mouse, ScreenLayout layout)
    {
        if (layout.TileAt(mouse.Column, mouse.Row) is { } tile)
        {
            _session.Brush = _session.Brush with { Tile = tile };
            if (mouse.Button == MouseButton.Right || _editingTile is not null)
            {
                _editingTile = tile;
            }
        }
        else if (layout.SwatchAt(mouse.Column, mouse.Row) is { } color)
        {
            _session.Brush = mouse.Button == MouseButton.Right
                ? _session.Brush with { Background = (byte)color }
                : _session.Brush with { Foreground = (byte)color };
        }
    }

    private void DragTo(MouseEvent mouse, ScreenLayout layout, int docX, int docY)
    {
        switch (_stroke)
        {
            case Stroke.Paint when mouse.Button == MouseButton.Left:
                // Moves arrive per cell entered, but a fast drag can jump several cells; the line between keeps the stroke whole.
                foreach (var (lineX, lineY) in CellLine.Between(_lastPaint, (docX, docY)))
                {
                    PaintAt(lineX, lineY);
                }

                _lastPaint = (docX, docY);
                break;
            case Stroke.Pixels when mouse.Button == MouseButton.Left && _editingTile is { } tile:
                var grid = layout.Editor(_session.Document.Tileset.Width, _session.Document.Tileset.Height);
                if (grid.PixelAt(mouse.Column, mouse.Row) is var (x, y))
                {
                    SetPixel(tile, x, y);
                }

                break;
            case Stroke.Pan when mouse.Button == MouseButton.Middle:
                _viewX = _panStart.ViewX - (mouse.Column - _panStart.Column);
                _viewY = _panStart.ViewY - (mouse.Row - _panStart.Row);
                ClampView();
                break;
        }
    }

    private void PaintAt(int docX, int docY)
    {
        if (_session.Paint(docX, docY, checkpoint: !_strokeChanged))
        {
            _strokeChanged = true;
        }
    }

    private void SetPixel(int index, int x, int y)
    {
        var tile = _session.Document.Tileset[index];
        var mask = tile.Mask.With(x, y, _strokeValue);
        if (!ReferenceEquals(mask, tile.Mask))
        {
            _session.SetTile(index, tile with { Mask = mask }, checkpoint: !_strokeChanged);
            _strokeChanged = true;
        }
    }

    private void ScrollBy(int dx, int dy)
    {
        _viewX += dx;
        _viewY += dy;
        ClampView();
    }

    private void ClampView()
    {
        var view = Layout.View;
        _viewX = Math.Clamp(_viewX, 0, Math.Max(0, _session.Document.Columns - view.Width));
        _viewY = Math.Clamp(_viewY, 0, Math.Max(0, _session.Document.Rows - view.Height));
    }

    private void Say(string message, bool error = false)
    {
        _message = message;
        _messageIsError = error;
    }
}
