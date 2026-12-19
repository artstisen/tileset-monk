using System.Globalization;
using AsciiCanvas;

namespace TilesetMonk.App;

/// <summary>
/// The app: reads input from the canvas, changes the <see cref="Session"/>, and redraws. Input handling is here; commands are in
/// <c>MonkApp.Commands.cs</c> and drawing in <c>MonkApp.Drawing.cs</c>. It needs no window: tests call <see cref="Start"/> and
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
    private sealed record Confirmation(Action OnYes, string OnNo);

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

        SaveTilesetsIfChanged();
        SavePalettesIfChanged();
        Draw();
    }

    /// <summary>Handles an input event and all others that wait, then draws once.</summary>
    /// <returns>False when the app should end.</returns>
    public bool Step(InputEvent input)
    {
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

            SaveTilesetsIfChanged();
            SavePalettesIfChanged();
            Draw();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The outermost boundary: an error no command expected would otherwise close the window and lose the drawing.
            // The editors and questions are closed and the zoom is reset, so the screen can be drawn again.
            Recover(ex);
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
                canvas.Present();
            }
        }

        return true;
    }

    // While a question waits: y or Enter says yes, n or Esc says no, a click anywhere says no. Typed text and other keys are
    // ignored, so a stray key cannot answer it.
    private void Answer(Confirmation question, InputEvent input)
    {
        bool? yes = input switch
        {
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
            Say(question.OnNo);
        }
    }

    private void Ask(string question, Action onYes, string onNo)
    {
        _confirm = new Confirmation(onYes, onNo);
        Say(question);
    }

    // The tilesets and the last commands come back at the next start: they are read from the data folder here, and saved when
    // they change.
    private void LoadDataFolder()
    {
        string folder;
        try
        {
            folder = dataFolder ?? DataFolder.Resolve();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say($"The data folder could not be made ({ex.Message}); using the built-in tiles.", error: true);
            return;
        }

        try
        {
            // A data folder from before there were several tilesets has one tileset file; it becomes the first tileset.
            var tilesetsFolder = Path.Combine(folder, TilesetStore.FolderName);
            var oldTileset = Path.Combine(folder, DataFolder.TilesetFile);
            var library = TilesetStore.Load(tilesetsFolder);
            _savedLibrary = library;
            library ??= File.Exists(oldTileset) ? new TilesetLibrary([ProjectFile.LoadTileset(oldTileset)]) : null;
            if (library is not null)
            {
                _session.StartWith(library);
            }

            _tilesetsFolder = tilesetsFolder;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Say($"The saved tilesets could not be read ({ex.Message}); using the built-in tiles, which are not saved.", error: true);
        }

        try
        {
            var palettesFolder = Path.Combine(folder, PaletteStore.FolderName);
            var palettes = PaletteStore.Load(palettesFolder);
            _savedPalettes = palettes;
            if (palettes is not null)
            {
                _session.StartWith(palettes);
            }

            _palettesFolder = palettesFolder;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Say($"The saved palettes could not be read ({ex.Message}); using the built-in palette, which is not saved.", error: true);
        }

        try
        {
            _historyFile = Path.Combine(folder, CommandHistory.FileName);
            _commandLine.Restore(CommandHistory.Read(_historyFile));
            LoadActions(folder);
            _makerFile = Path.Combine(folder, MakerFile.FileName);
            (_author, _copyright) = MakerFile.Read(_makerFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say($"The saved commands could not be read ({ex.Message}).", error: true);
        }
    }

    // Saved after each command, so the commands typed are kept whenever the program stops. If saving fails, it stops trying.
    private void SaveHistory()
    {
        if (_historyFile is null)
        {
            return;
        }

        try
        {
            CommandHistory.Write(_historyFile, _commandLine.History);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say($"The commands could not be saved to the data folder ({ex.Message}).", error: true);
            _historyFile = null;
        }
    }

    // Saved when the library object changes (it is immutable, so a new object is a change; only the tilesets that changed are
    // written), but not in the middle of a tile-editor stroke. The writes are safe (SafeFile), so a crash never leaves a half
    // file. If saving fails, it stops trying.
    private void SaveTilesetsIfChanged()
    {
        var library = _session.Library;
        if (_tilesetsFolder is null || _stroke != Stroke.None || ReferenceEquals(library, _savedLibrary))
        {
            return;
        }

        try
        {
            TilesetStore.Save(_tilesetsFolder, library, _savedLibrary);
            _savedLibrary = library;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say($"The tilesets could not be saved to the data folder ({ex.Message}).", error: true);
            _tilesetsFolder = null;
        }
    }

    // Saved as the tilesets are: when the library object changes, only the palettes that changed, never the picture palette.
    private void SavePalettesIfChanged()
    {
        var palettes = _session.Palettes;
        if (_palettesFolder is null || _stroke != Stroke.None || ReferenceEquals(palettes, _savedPalettes))
        {
            return;
        }

        try
        {
            PaletteStore.Save(_palettesFolder, palettes, _savedPalettes);
            _savedPalettes = palettes;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say($"The palettes could not be saved to the data folder ({ex.Message}).", error: true);
            _palettesFolder = null;
        }
    }

    /// <returns>False when the app should end.</returns>
    private bool Handle(InputEvent input)
    {
        if (_confirm is { } question)
        {
            Answer(question, input);
            return true;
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
                if (_commandLine.Text.Length > 0)
                {
                    _commandLine.Clear();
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
            case Key.Tab:
                CompletePath();
                break;
            case Key.F1:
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
            case Key.PageUp when _showHelp:
                _helpTop -= Math.Max(1, Layout.HelpRows - 2);
                break;
            case Key.PageDown when _showHelp:
                _helpTop += Math.Max(1, Layout.HelpRows - 2);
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
        // The drawing has a zoom of its own: the cell under the pointer comes from its position in screen pixels.
        var tiles = _session.Document.Tileset;
        var (docX, docY) = _drawing.CellAt(mouse.PixelX, mouse.PixelY, layout.View, CellSizeNow(), tiles.Width, tiles.Height);

        _hover = !inView || _editingTile is not null || _managerOpen ? null
            : _tab == PanelTab.Tiles ? (docX, docY)
            : _tab == PanelTab.Pixel ? PixelUnder(mouse, layout)
            : null;

        switch (mouse.Action)
        {
            case MouseAction.Wheel when (mouse.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0:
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

    // A color code waits only while the color editor is open; what was typed of it is no command.
    private void EndHexInputWithoutEditor()
    {
        if (_hexInput && _colorEditor is null)
        {
            _hexInput = false;
            _commandLine.Clear();
        }
    }

    // Enter takes the color code typed as the editor's new color, and Esc stops waiting for one; the editor stays open. Other keys
    // edit the command line.
    private bool HandleHexKey(ColorEditor editor, Key key)
    {
        switch (key)
        {
            case Key.Escape:
                _hexInput = false;
                _commandLine.Clear();
                Say("No color code typed; the color editor is still open.");
                return true;
            case Key.Enter:
                var text = _commandLine.Text.Trim();
                if (!ColorMath.TryParseHex(text, out var color))
                {
                    Say($"'{text}' is not a color code; type #rrggbb (the # may be left out), or Esc.", error: true);
                    return true;
                }

                editor.Pick(color);
                _hexInput = false;
                _commandLine.Clear();
                Say($"New color {ColorMath.ToHex(color)}. Done or Enter uses it, Esc cancels.");
                return true;
            default:
                return false;
        }
    }

    private bool HandleColorEditorKey(ColorEditor editor, Key key)
    {
        switch (key)
        {
            case Key.Enter:
                UseEditedColor(editor);
                return true;
            case Key.Escape:
                _colorEditor = null;
                Say("Color not changed.");
                return true;
            case Key.Left or Key.Right:
                editor.Step(key == Key.Right ? 1 : -1, 0, 0);
                return true;
            case Key.Up or Key.Down:
                editor.Step(0, key == Key.Up ? 1 : -1, 0);
                return true;
            case Key.PageUp or Key.PageDown:
                editor.Step(0, 0, key == Key.PageUp ? 1 : -1);
                return true;
            default:
                return false;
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
        var question = _session.SourceImage is not null
            ? $"Resample to {columns} x {rows}? The picture is converted again, losing any unsaved changes. y/n"
            : $"Scale the drawing to {columns} x {rows}? Cells are repeated or left out to fit, losing any unsaved changes. y/n";
        Ask(cuts ? $"Pixels outside the new grid are cut off. {question}" : question, Resample, "Grid not changed.");
    }

    // index is the palette index, for a palette color.
    private void OpenColorEditor(ColorEditorTarget target, int index = 0)
    {
        var document = _session.Document;
        var needed = EditorColorCount(target);
        if (_session.Colors.Count + needed > Session.MaxColors)
        {
            Say($"The color editor needs {needed} free colors; the palette shown has {_session.Colors.Count} of {Session.MaxColors}.", error: true);
            return;
        }

        uint original;
        switch (target)
        {
            case ColorEditorTarget.PaletteColor:
                original = _session.Colors[index];
                break;
            case ColorEditorTarget.Outline:
                original = document.Outline.Color;
                break;
            default:
                if (_session.CanvasColor is not { } canvasColor)
                {
                    Say("No cell is empty, so there is no canvas color to change.", error: true);
                    return;
                }

                original = canvasColor;
                break;
        }

        _editingTile = null;
        _showHelp = false;
        _colorEditor = new ColorEditor(target, original, index);
        _editorPalette = _session.Palettes.CurrentId;
        Say("Click a variation or a palette color to select it; arrows and PageUp/PageDown step. Done or Enter uses the color, Esc cancels.");
    }

    private void UseEditedColor(ColorEditor editor)
    {
        _colorEditor = null;
        if (editor.Current == editor.Original)
        {
            Say("Color not changed.");
            return;
        }

        var color = ColorMath.ToHex(editor.Current);
        var was = ColorMath.ToHex(editor.Original);
        switch (editor.Target)
        {
            case ColorEditorTarget.PaletteColor:
                _session.SetColor(editor.Index, editor.Current);
                Say($"Color {editor.Index} set to {color} (was {was}). Ctrl+Z undoes it.");
                break;
            case ColorEditorTarget.Outline:
                // Choosing an outline color switches the outline on, as a width click does: the color is chosen to be seen.
                _session.SetOutline(_session.Document.Outline with { Visible = true, Color = editor.Current });
                Say($"Outline color set to {color} (was {was}). Ctrl+Z undoes it.");
                break;
            case ColorEditorTarget.PictureColor:
                UsePictureColor(editor);
                break;
            default:
                RunSafely(() => SetCanvasColor(editor.Current));
                break;
        }
    }

    private void SetCanvasColor(uint color)
    {
        var was = _session.CanvasColor;
        var changed = _session.SetCanvasColor(color);
        Say(changed == 0 || was is null
            ? "No empty cells to change."
            : string.Create(CultureInfo.InvariantCulture, $"Canvas color set to {ColorMath.ToHex(color)} (was {ColorMath.ToHex(was.Value)}): {changed} empty cells. Ctrl+Z undoes it."));
    }

    // The color editor shows the palette to start from, but for a picture color: the Pre tab's canvas palette holds the preview.
    private int EditorPaletteCount(ColorEditor editor) => editor.Target == ColorEditorTarget.PictureColor ? 0 : _session.Colors.Count;

    // The canvas colors the editor needs after the panel's palette: the canvas color's swatch and the editor's swatches.
    private static int EditorColorCount(ColorEditorTarget target) => target == ColorEditorTarget.PictureColor ? ColorEditor.ColorCount : ColorEditor.ColorCount + 1;

    // A click in the color editor's box: a swatch makes that color the current one; other clicks in the box do nothing.
    private bool PressInColorEditor(MouseEvent mouse, ScreenLayout layout)
    {
        if (_colorEditor is not { } editor)
        {
            return false;
        }

        var palette = _session.Colors;
        var place = ColorEditorLayout.For(layout.View, EditorPaletteCount(editor));
        if (!place.Box.Contains(mouse.Column, mouse.Row))
        {
            return false;
        }

        if (place.PaletteAt(mouse.Column, mouse.Row) is { } paletteColor)
        {
            editor.Pick(palette[paletteColor]);
        }
        else if (place.GridAt(mouse.Column, mouse.Row) is var (hue, light))
        {
            editor.Step(hue, light, 0);
        }
        else if (place.SaturationAt(mouse.Column, mouse.Row) is { } saturation)
        {
            editor.Step(0, 0, saturation);
        }
        else if (place.Old.Contains(mouse.Column, mouse.Row))
        {
            editor.Reset();
        }
        else if (place.New.Contains(mouse.Column, mouse.Row) || place.Done.Contains(mouse.Column, mouse.Row))
        {
            UseEditedColor(editor);
        }
        else if (place.Hex.Contains(mouse.Column, mouse.Row))
        {
            _hexInput = true;
            _commandLine.Clear();
            Say("Type a color code (#rrggbb) and press Enter; Esc cancels.");
        }

        return true;
    }

    private void PressInView(MouseEvent mouse, ScreenLayout layout, int docX, int docY)
    {
        // In the preview, a left-click picks a picture color to change; Ctrl+left and the middle button scroll it.
        if (_tab == PanelTab.Pre)
        {
            var control = (mouse.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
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
            case MouseButton.Left when (mouse.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0:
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

    private void Recover(Exception error)
    {
        _managerOpen = false;
        _managerDrag = null;
        _managerDropTarget = null;
        _colorEditor = null;
        _editingTile = null;
        _hexInput = false;
        _confirm = null;
        EndStroke();
        _showHelp = false;
        _stamp = null;
        _stampShown = null;
        _tab = PanelTab.Tiles;
        _commandLine.Clear();
        _drawing = new DrawingView(1);
        _zoomChosen = false;
        _image = null;
        ClampDrawing();
        Say($"That did not work ({error.GetType().Name}: {error.Message}). The drawing is kept; Ctrl+Z undoes the last change.", error: true);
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

        if ((mouse.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0)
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
