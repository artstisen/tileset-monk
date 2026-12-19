using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>
/// The app: reads input from the canvas, changes the <see cref="Session"/>, and redraws. Input handling is here; commands are in
/// <c>MonkApp.Commands.cs</c>, drawing in <c>MonkApp.Drawing.cs</c>, and each tab, editor and other part in a file of the same
/// kind (<c>MonkApp.Panel.cs</c>, <c>MonkApp.Out.cs</c>). It needs no window: tests call <see cref="Start"/> and
/// <see cref="Step"/> and read the cells.
/// </summary>
/// <param name="canvas">The canvas to draw on and read input from.</param>
/// <param name="startFile">A project or picture to open at start, or null.</param>
/// <param name="dataFolder">Where the tilesets, palettes and commands are kept; null for <see cref="DataFolder.Resolve()"/>.</param>
public sealed partial class MonkApp(CellCanvas canvas, string? startFile = null, string? dataFolder = null)
{
    private readonly Session _session = new();
    private readonly CommandLine _commandLine = new();

    private double _startFontSize;
    private int? _editingTile;

    // The first tile row the panel shows, and the brush tile it last scrolled to (a new brush tile is scrolled into view).
    private int _tileTop;
    private int _shownBrushTile = -1;
    private ColorEditor? _colorEditor;

    // Set by each Draw: the first canvas slot of the color editor's swatches (the panel's palette comes first, color i in slot i).
    private int _editorFirst;

    // The canvas slot of the canvas color's swatch in the panel.
    private int _canvasSlot;
    private readonly PaletteAdjuster _adjuster = new();
    private bool _outlineRow;
    private bool _offsetRow;
    private int? _gridColumns;
    private Confirmation? _confirm;
    private string? _answerText;
    private string? _tilesetsFolder;
    private string? _historyFile;
    private TilesetLibrary? _savedLibrary;
    private string? _palettesFolder;
    private PaletteLibrary? _savedPalettes;
    private bool _showHelp;

    // The palette a palette color editor and the tileset a tile editor were opened for.
    private Guid _editorPalette;
    private Guid _editorTileset;

    // True while the color editor waits for a color code typed on the command line (its Hex button).
    private bool _hexInput;
    private int _helpTop;
    private bool _appearanceChanged = true;
    private (int Column, int Row)? _hover;
    private string _message = "Type 'help' or press F1. Start with: open <picture>";
    private bool _messageIsError;

    private Stroke _stroke;
    private bool _strokeChanged;
    private bool _strokeValue;
    private byte _eraseColor;
    private (int X, int Y) _lastPaint;

    // A yes/no question (shown on the message line when asked), such as before Resample; nothing else happens until it is answered.
    private sealed record Confirmation(Action OnYes, Action OnNo, bool EnterIsYes);

    // True once the app should end.
    private bool _leaving;

    private enum Stroke
    {
        None,
        Paint,
        Erase,
        Pixels,
        Pan,
        DrawPixels,
        RubPixels,
        Frame,
    }

    private ScreenLayout Layout =>
        new(canvas.Columns, canvas.Rows, _session.Tiles.Count, _session.Colors.Count, _tileTop, _tab);

    /// <summary>The open work.</summary>
    public Session Session => _session;

    /// <summary>Runs the app until the window is closed or the user quits.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        Start();
        while (Step(await canvas.Input.ReadAsync(cancellationToken).ConfigureAwait(false)))
        {
        }

        canvas.Exit();
    }

    /// <summary>Reads the data folder, opens any start file and draws the first screen.</summary>
    public void Start()
    {
        _session.AppearanceChanged += () => _appearanceChanged = true;
        canvas.CursorShape = CursorShape.Bar;
        _startFontSize = canvas.FontSize;
        canvas.ReportsPixelMoves = true;
        LoadDataFolder();
        if (startFile is not null)
        {
            Execute($"open \"{startFile}\"");
        }

        if (_loadWarning is not null)
        {
            Say(_loadWarning, error: true);
        }

        SaveTilesetsIfChanged();
        SavePalettesIfChanged();
        Draw();
    }

    /// <summary>Handles an input event and all others that wait, then draws once.</summary>
    /// <returns>False when the app should end.</returns>
    public bool Step(InputEvent input)
    {
        var handled = false;
        try
        {
            // Handle everything waiting (a fast mouse drag sends many moves) before drawing once.
            var keepRunning = Handle(input);
            while (keepRunning && canvas.Input.TryRead(out var more))
            {
                keepRunning = Handle(more);
            }

            if (!keepRunning)
            {
                return false;
            }

            handled = true;
            _saveAgain = input is KeyEvent or MouseEvent { Action: MouseAction.Press };
            SaveTilesetsIfChanged();
            SavePalettesIfChanged();
            Draw();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The outermost boundary: an error no command expected would otherwise close the window and lose the drawing.
            // The editors and questions are closed and the zoom is reset, so the screen can be drawn again.
            // When drawing failed, the command line is kept: a command is typed letter by letter, and each draws the screen.
            var (said, typed) = (_message, _commandLine.Text);
            Recover(ex, keepLine: handled);
            try
            {
                Draw();
            }
            catch (Exception again) when (again is not OperationCanceledException)
            {
                // Still not: the message alone, so the drawing can at least be saved.
                canvas.PictureLayer = null;
                canvas.Clear(UiColors.Normal);
                canvas.Write(0, 0, $"The screen cannot be drawn ({again.GetType().Name}: {again.Message}).", UiColors.Normal);
                canvas.Write(0, 1, "Type save <file.tmonk> and Enter to save the drawing, or Ctrl+Z to undo the last change.", UiColors.Normal);
                canvas.Write(0, 2, $"> {typed}", UiColors.Normal);
                canvas.Write(0, 3, said, UiColors.Normal);
                canvas.Present();
            }
        }

        // Only then the window asks before it closes (CloseRequestedEvent): otherwise it closes at once, as when the computer is
        // turned off.
        canvas.InterceptClose = _session.HasUnsavedChanges;
        return true;
    }

    // While a question waits: y or Enter says yes, n or Esc says no, a click anywhere says no. Any other text typed or pasted says no
    // too and goes to the command line: someone types another command, and a y in it must not answer.
    private void Answer(Confirmation question, InputEvent input)
    {
        var typed = input switch
        {
            TextEvent { Text: not ("y" or "Y" or "n" or "N") } text when text.Text.Any(letter => !char.IsControl(letter)) => text.Text,
            PasteEvent paste => paste.Text,
            _ => null,
        };
        bool? yes = input switch
        {
            TextEvent { Text: "y" or "Y" } => true,
            TextEvent { Text: "n" or "N" } => false,
            _ when typed is not null => false,
            KeyEvent { Key: Key.Enter } when !question.EnterIsYes => null,
            KeyEvent { Key: Key.Y or Key.Enter } answer when (answer.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta | KeyModifiers.Alt)) == 0 => true,
            KeyEvent { Key: Key.N or Key.Escape } => false,
            MouseEvent { Action: MouseAction.Press } => false,
            _ => null,
        };

        if (yes is null)
        {
            return;
        }

        _confirm = null;
        _answerText = input is KeyEvent { Key: Key.Y } ? "y" : input is KeyEvent { Key: Key.N } ? "n" : null;
        if (yes.Value)
        {
            RunSafely(question.OnYes);
        }
        else
        {
            RunSafely(question.OnNo);
        }

        if (typed is not null)
        {
            _commandLine.Insert(typed);
        }
    }

    private void Ask(string question, Action onYes, string onNo, bool enterIsYes = true) =>
        Ask(question, onYes, () => Say(onNo), enterIsYes);

    private void Ask(string question, Action onYes, Action onNo, bool enterIsYes = true)
    {
        _confirm = new Confirmation(onYes, onNo, enterIsYes);
        Say(question);
    }

    // quit, or the window closed by the user. Enter does not say yes: unsaved work is gone then, with no way back.
    private void Leave()
    {
        if (!_session.HasUnsavedChanges)
        {
            _leaving = true;
            return;
        }

        Ask("Quit without saving? Any unsaved changes are lost. y/n", () => _leaving = true, "Not closed. Ctrl+S saves the project.", enterIsYes: false);
    }

    /// <returns>False when the app should end.</returns>
    private bool Handle(InputEvent input)
    {
        if (input is CloseRequestedEvent)
        {
            // Over any other question, which is then not answered.
            _confirm = null;
            Leave();
            return !_leaving;
        }

        if (_confirm is { } question)
        {
            Answer(question, input);
            return !_leaving;
        }

        // A letter key arrives as a key press and then as typed text; the text of the y or n that answered is not typed.
        if (_answerText is { } answer)
        {
            _answerText = null;
            if (input is TextEvent typed && typed.Text.Equals(answer, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        // A row of clicks on the palette buttons is one undo step; anything else the user does ends the row (the totals stay).
        // The same goes for the outline's width buttons.
        var pressed = input is MouseEvent { Action: MouseAction.Press } mouseDown ? mouseDown : null;
        if (input is KeyEvent or TextEvent or PasteEvent || (pressed is not null && Layout.AdjustButtonAt(pressed.Column, pressed.Row) is null))
        {
            _adjuster.EndRow();
        }

        if (input is KeyEvent or TextEvent or PasteEvent || (pressed is not null && Layout.OutlineButtonAt(pressed.Column, pressed.Row) is null))
        {
            _outlineRow = false;
        }

        if (input is KeyEvent or TextEvent or PasteEvent || (pressed is not null && Layout.ShadeOffsetButtonAt(pressed.Column, pressed.Row) is null))
        {
            _offsetRow = false;
        }

        switch (input)
        {
            case KeyEvent key:
                return HandleKey(key);
            case TextEvent { Text: "\t" }:
                // Tab completes file names (a key press); its text is not typed.
                break;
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
        // Ctrl+Alt is how Windows tells AltGr, which types characters such as } and ż: no shortcut.
        var command = (key.Modifiers & KeyModifiers.Meta) != 0 || (key.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt)) == KeyModifiers.Control;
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

        EndHexInputWithoutEditor();

        // The help is on top: Esc closes it and PageUp/PageDown scroll it, before any editor below gets the key.
        if (_showHelp && key.Key is Key.Escape or Key.PageUp or Key.PageDown)
        {
            if (key.Key == Key.Escape)
            {
                _showHelp = false;
            }
            else
            {
                _helpTop += (key.Key == Key.PageDown ? 1 : -1) * Math.Max(1, Layout.HelpRows - 2);
            }

            return true;
        }

        if (_hexInput && _colorEditor is { } hexEditor && HandleHexKey(hexEditor, key.Key))
        {
            return true;
        }

        // The help covers the color editor, so keys for it wait until the help is closed.
        if (_colorEditor is { } editor && !_showHelp && !_hexInput && _commandLine.Text.Length == 0 && HandleColorEditorKey(editor, key.Key))
        {
            return true;
        }

        if (_stamp is not null && !_showHelp && _colorEditor is null && _commandLine.Text.Length == 0 && HandleStampKey(key.Key, shift))
        {
            return true;
        }

        if (_tab == PanelTab.Out && !_showHelp && _colorEditor is null && _commandLine.Text.Length == 0 && HandleOutKey(key.Key, shift))
        {
            return true;
        }

        // The help covers the manager, so its keys wait until the help is closed.
        if (_managerOpen && !_showHelp && _editingTile is null && _colorEditor is null && _commandLine.Text.Length == 0 && HandleManagerKey(key.Key))
        {
            return true;
        }

        switch (key.Key)
        {
            case Key.Enter:
                {
                    var line = _commandLine.Submit();
                    if (line.Length > 0)
                    {
                        SaveHistory();
                    }

                    return Execute(line);
                }
            case Key.Escape:
                if (_commandLine.Text.Length == 0 && _editingTile is not null)
                {
                    return Execute("done");
                }

                _commandLine.Clear();
                break;
            case Key.Tab:
                CompletePath();
                break;
            case Key.F1:
                // The help covers the drawing: a stroke would go on unseen.
                EndStroke();
                EndManagerDrag();
                _showHelp = !_showHelp;
                _helpTop = 0;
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
        // The drawing is zoomed apart from the screen: the cell under the pointer comes from its position in screen pixels.
        var tiles = _session.Document.Tileset;
        var (docX, docY) = _drawing.CellAt(mouse.PixelX, mouse.PixelY, layout.View, CellSizeNow(), tiles.Width, tiles.Height);

        _hover = !inView || _editingTile is not null || _managerOpen ? null
            : _tab == PanelTab.Tiles ? (docX, docY)
            : _tab == PanelTab.Pixel ? PixelUnder(mouse, layout)
            : null;

        switch (mouse.Action)
        {
            case MouseAction.Wheel when IsCommand(mouse):
                // Zooms around the pointer, so what is under it stays there.
                ZoomDrawing(mouse.WheelDelta > 0 ? "in" : "out", inView ? (mouse.PixelX, mouse.PixelY) : null);
                break;
            case MouseAction.Wheel when _showHelp:
                _helpTop -= Math.Sign(mouse.WheelDelta) * 3;
                break;
            case MouseAction.Press when _showHelp && _helpLines.Length > layout.HelpRows && layout.HelpButtonAt(mouse.Column, mouse.Row) is { } direction:
                _helpTop += direction * Math.Max(1, layout.HelpRows / 2);
                break;
            case MouseAction.Wheel when _tab == PanelTab.Tiles && layout.InTiles(mouse.Column, mouse.Row):
                ScrollTiles(-Math.Sign(mouse.WheelDelta));
                break;
            case MouseAction.Wheel when inView && _editingTile is null && _managerOpen && _tab == PanelTab.Tiles:
                ScrollManager(mouse, layout);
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
            case MouseAction.Press when _showHelp:
                // A click closes the help and does nothing else, so it cannot paint or press a button unseen.
                _showHelp = false;
                break;
            case MouseAction.Press:
                if (inView)
                {
                    PressInView(mouse, layout, docX, docY);
                }
                else if (layout.ZoomButtonAt(mouse.Column, mouse.Row) is { } zoomButton)
                {
                    PressZoomButton(zoomButton);
                }
                else if (layout.ActionButtonAt(mouse.Column, mouse.Row) is { } button)
                {
                    PressButtonRow(button);
                }
                else
                {
                    PressInPanel(mouse, layout);
                }

                break;
            case MouseAction.Move when _managerDrag is not null:
                DragInManager(mouse, layout);
                break;
            case MouseAction.Move when _stamp is not null && _stroke == Stroke.None:
                if (inView && !_showHelp)
                {
                    MoveStampTo(PixelUnder(mouse, layout));
                }

                break;
            case MouseAction.Move:
                DragTo(mouse, layout, docX, docY);
                break;
            case MouseAction.Release:
                EndStroke();
                DropInManager(mouse, layout);
                break;
        }
    }

    private void AskResample()
    {
        var document = _session.Document;
        var columns = _gridColumns ?? document.Columns;
        if (columns == document.Columns)
        {
            Say("Choose another size with - and + first, then Resample.");
            return;
        }

        void Resample()
        {
            _session.Resample(columns);
            _gridColumns = null;
            DocumentReplaced();
            Say($"Grid {_session.Document.Columns} x {_session.Document.Rows}. Ctrl+Z brings the earlier grid back.");
        }

        // Only unsaved changes can be lost: a saved document can be opened again, and a picture just converted is converted
        // again the same way. Pixels are kept, but for those outside a smaller grid.
        var cuts = _session.ResampleCutsPixels(columns);
        if (!_session.HasUnsavedEdits && !cuts)
        {
            RunSafely(Resample);
            return;
        }

        var rows = _session.RowsForColumns(columns);
        var question = _session.CanConvert
            ? $"Resample to {columns} x {rows}? The picture is converted again, losing any unsaved changes. y/n"
            : $"Scale the drawing to {columns} x {rows}? Cells are repeated or left out to fit, losing any unsaved changes. y/n";
        Ask(cuts ? $"Pixels outside the new grid are cut off. {question}" : question, Resample, "Grid not changed.");
    }

    private void PressInView(MouseEvent mouse, ScreenLayout layout, int docX, int docY)
    {
        // In the preview, a left-click picks a picture color to change; Ctrl+left and the middle button scroll it.
        if (_tab == PanelTab.Pre)
        {
            var control = IsCommand(mouse);
            if (mouse.Button is MouseButton.Middle || (mouse.Button is MouseButton.Left && control))
            {
                StartPan(mouse);
            }
            else if (mouse.Button is MouseButton.Left && !PressInColorEditor(mouse, layout))
            {
                RunSafely(() => PickPictureColor(mouse, layout));
            }

            return;
        }

        if (PressInColorEditor(mouse, layout))
        {
            return;
        }

        if (_tab == PanelTab.Pixel)
        {
            PressPixel(mouse, layout);
            return;
        }

        if (_tab == PanelTab.Out)
        {
            PressInOutView(mouse, layout);
            return;
        }

        if (_managerOpen && _editingTile is null)
        {
            PressInManager(mouse, layout);
            return;
        }

        if (_editingTile is { } tile)
        {
            if (mouse.Button == MouseButton.Left && layout.IsEditorDone(mouse.Column, mouse.Row))
            {
                Execute("done");
                return;
            }

            var grid = layout.Editor(_session.Tiles.Width, _session.Tiles.Height);
            if (mouse.Button == MouseButton.Left && grid.PixelAt(mouse.Column, mouse.Row) is var (x, y))
            {
                // A stroke sets every pixel it touches to the opposite of the first one, like a paint program.
                _strokeValue = !_session.Tiles[tile].Mask[x, y];
                _stroke = Stroke.Pixels;
                _strokeChanged = false;
                SetPixel(tile, x, y);
            }

            return;
        }

        switch (mouse.Button)
        {
            // Ctrl+left drag scrolls as the middle button does, for a mouse or touchpad without a middle button.
            case MouseButton.Left when IsCommand(mouse):
            case MouseButton.Middle:
                StartPan(mouse);
                break;
            case MouseButton.Left when (mouse.Modifiers & KeyModifiers.Alt) != 0 || _session.Brush.Mode == BrushMode.Erase:
                // Alt+left (or the brush in erase mode, for desktops that keep Alt+drag to move windows) erases: a blank tile in the
                // canvas color, taken once for the whole stroke.
                _stroke = Stroke.Erase;
                _strokeChanged = false;
                _eraseColor = _session.EraseColor();
                _lastPaint = (docX, docY);
                EraseAt(docX, docY);
                break;
            case MouseButton.Left:
                _stroke = Stroke.Paint;
                _strokeChanged = false;
                _lastPaint = (docX, docY);
                PaintAt(docX, docY);
                break;
            case MouseButton.Right:
                _session.Pick(docX, docY);
                break;
        }
    }

    // An editor for a palette color belongs to the palette it was opened for, and a tile editor to its tileset: when another
    // palette or tileset is shown (a pick, a command), or the index is gone, the editor closes.
    private void CloseStaleEditors()
    {
        if (_colorEditor is { Target: ColorEditorTarget.PaletteColor } editor
            && (_session.Palettes.CurrentId != _editorPalette || editor.Index >= _session.Colors.Count))
        {
            _colorEditor = null;
        }

        if (_editingTile is { } tile && (_session.Library.CurrentId != _editorTileset || tile >= _session.Tiles.Count))
        {
            _editingTile = null;
        }
    }

    private void Recover(Exception error, bool keepLine)
    {
        _managerOpen = false;
        EndManagerDrag();
        _colorEditor = null;
        _editingTile = null;
        keepLine &= !_hexInput;
        _hexInput = false;
        _confirm = null;
        EndStroke();
        _showHelp = false;
        DropStamp();
        _tab = PanelTab.Tiles;
        if (!keepLine)
        {
            _commandLine.Clear();
        }

        _drawing = new DrawingView(1);
        _zoomChosen = false;
        _image = null;
        ClampDrawing();
        Say($"That did not work ({error.GetType().Name}: {error.Message}). The drawing is kept; Ctrl+Z undoes the last change.", error: true);
    }

    private void DragTo(MouseEvent mouse, ScreenLayout layout, int docX, int docY)
    {
        // A paint or erase stroke stops at the edge of the view: cells beyond it are not seen.
        if (_stroke is Stroke.Paint or Stroke.Erase)
        {
            var document = _session.Document;
            var (column, row, columns, rows) = _drawing.VisibleCells(
                layout.View, CellSizeNow(), document.Tileset.Width, document.Tileset.Height, document.Columns, document.Rows);
            docX = Math.Clamp(docX, column, column + columns - 1);
            docY = Math.Clamp(docY, row, row + rows - 1);
        }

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
            case Stroke.Erase when mouse.Button == MouseButton.Left:
                foreach (var (lineX, lineY) in CellLine.Between(_lastPaint, (docX, docY)))
                {
                    EraseAt(lineX, lineY);
                }

                _lastPaint = (docX, docY);
                break;
            case Stroke.Pixels when mouse.Button == MouseButton.Left && _editingTile is { } tile:
                var grid = layout.Editor(_session.Tiles.Width, _session.Tiles.Height);
                if (grid.PixelAt(mouse.Column, mouse.Row) is var (x, y))
                {
                    SetPixel(tile, x, y);
                }

                break;
            case Stroke.DrawPixels or Stroke.RubPixels when mouse.Button == MouseButton.Left:
                DragPixels(mouse, layout);
                break;
            case Stroke.Frame when mouse.Button == MouseButton.Left:
                DragFrame(mouse, layout);
                break;
            case Stroke.Pan when mouse.Button is MouseButton.Middle or MouseButton.Left:
                // Smooth: the drawing moves with the pointer, pixel for pixel.
                _drawing = _drawing with
                {
                    ScrollX = _panStartPixel.ScrollX - ((mouse.PixelX - _panStartPixel.X) / _drawing.Zoom),
                    ScrollY = _panStartPixel.ScrollY - ((mouse.PixelY - _panStartPixel.Y) / _drawing.Zoom),
                };
                ClampDrawing();
                break;
        }
    }

    private void PaintAt(int docX, int docY)
    {
        try
        {
            if (_session.Paint(docX, docY, checkpoint: !_strokeChanged))
            {
                _strokeChanged = true;
            }
        }
        catch (InvalidOperationException ex)
        {
            // A tile that cannot join the drawing (another size, or the drawing has all the tiles it can hold).
            Say(ex.Message, error: true);
        }
    }

    private void EraseAt(int docX, int docY)
    {
        try
        {
            if (_session.Erase(docX, docY, _eraseColor, checkpoint: !_strokeChanged))
            {
                _strokeChanged = true;
            }
        }
        catch (InvalidOperationException ex)
        {
            Say(ex.Message, error: true);
        }
    }

    private void SetPixel(int index, int x, int y)
    {
        var tile = _session.Tiles[index];
        var mask = tile.Mask.With(x, y, _strokeValue);
        if (!ReferenceEquals(mask, tile.Mask))
        {
            _session.SetTile(index, tile with { Mask = mask }, checkpoint: !_strokeChanged);
            _strokeChanged = true;
        }
    }

    // Scrolls by screen cells: the drawing (or the preview) moves by as many screen pixels.
    private void ScrollBy(int dx, int dy)
    {
        var cell = CellSizeNow();
        _drawing = _drawing with
        {
            ScrollX = _drawing.ScrollX + (dx * cell.Width / _drawing.Zoom),
            ScrollY = _drawing.ScrollY + (dy * cell.Height / _drawing.Zoom),
        };
        ClampDrawing();
    }

    // Ctrl, or Command on a Mac, held with the mouse.
    private static bool IsCommand(MouseEvent mouse) => (mouse.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;

    // The middle button, or Ctrl+left, scrolls the drawing in every tab.
    private static bool StartsPan(MouseEvent mouse) => mouse.Button == MouseButton.Middle || (mouse.Button == MouseButton.Left && IsCommand(mouse));

    private void EndStroke()
    {
        _stroke = Stroke.None;
        _strokeChanged = false;
    }

    private void Say(string message, bool error = false)
    {
        _message = message;
        _messageIsError = error;
    }
}
