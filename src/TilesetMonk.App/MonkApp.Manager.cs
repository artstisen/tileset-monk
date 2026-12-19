using System.Globalization;
using AsciiCanvas;

namespace TilesetMonk.App;

// The tileset manager: the tileset shown at the left, with its tiles large, and a tileset to take tiles from at the right. The
// tile selected is the brush tile, so the panel and the manager always agree. It belongs to the Tiles tab and takes the place of
// the drawing in the view; the tile editor opens over it and gives it back when done.
public sealed partial class MonkApp
{
    private static readonly Tileset _builtInTiles = BuiltInTiles.Create();
    private static readonly Tileset _builtInLetters = BuiltInTiles.Letters();

    // The source id of the built-in letters; library ids are random, so they never match it.
    private static readonly Guid _lettersSource = new("1e77e125-0000-4000-8000-000000000001");

    private bool _managerOpen;

    // The tileset to take tiles from, by its id, so adding or deleting tilesets does not change it; null for the built-in tiles
    // (a tileset deleted gives them too), and _lettersSource for the built-in letters and digits.
    private Guid? _managerSourceId;

    // The first grid row shown at the left and at the right.
    private int _managerTop;
    private int _managerSourceTop;

    // A tile being dragged to another place in the tileset shown, and the tile it would take the place of.
    private int? _managerDrag;
    private int? _managerDropTarget;

    // The index of the source tileset in the library, or -1 for the built-in tiles.
    private int ManagerSourceIndex => _managerSourceId is { } id ? _session.Library.Ids.ToList().IndexOf(id) : -1;

    private Tileset ManagerSource =>
        ManagerSourceIndex is var index and >= 0 ? _session.Library.Sets[index]
        : _managerSourceId == _lettersSource ? _builtInLetters
        : _builtInTiles;

    private string ManagerSourceName =>
        ManagerSourceIndex is var index and >= 0 ? string.Create(CultureInfo.InvariantCulture, $"tileset {index + 1}")
        : _managerSourceId == _lettersSource ? "the built-in letters"
        : "the built-in tiles";

    private TilesetManagerLayout ManagerLayout(ScreenLayout layout) => TilesetManagerLayout.For(layout.View, _session.Tiles, ManagerSource);

    private void OpenManager()
    {
        _colorEditor = null;
        _showHelp = false;
        ShowTab(PanelTab.Tiles);
        _managerOpen = true;
        Say("Tileset manager: click a tile to select it, or a tile at the right to add a copy. Esc or Done closes it.");
    }

    private void CloseManager()
    {
        _managerOpen = false;
        _editingTile = null;
        _managerDrag = null;
        _managerDropTarget = null;
        Say("Tileset manager closed.");
    }

    private void DrawManager(ScreenLayout screen)
    {
        // Nothing of the manager reaches into the panel, where a click would not get to it.
        using var clip = canvas.PushClip(screen.View);
        var layout = ManagerLayout(screen);
        var tiles = _session.Tiles;
        var source = ManagerSource;
        var text = new CellStyle(UiColors.Text, UiColors.Panel);
        var heading = new CellStyle(UiColors.Accent, UiColors.Panel);
        var dim = new CellStyle(UiColors.Dim, UiColors.Panel);
        _managerTop = Math.Clamp(_managerTop, 0, layout.MaxTop(source: false));
        _managerSourceTop = Math.Clamp(_managerSourceTop, 0, layout.MaxTop(source: true));

        canvas.Fill(screen.View, ' ', text);
        canvas.Write(layout.Left, layout.TitleRow, "Tileset manager", heading);
        canvas.Write(layout.DoneColumn, layout.TitleRow, " Done ", UiColors.ButtonActive);

        var library = _session.Library;
        canvas.Write(layout.Left, layout.HeadingRow, " < ", UiColors.Button);
        canvas.Write(layout.Left + 4, layout.HeadingRow, " > ", UiColors.Button);
        canvas.Write(
            layout.Left + 8,
            layout.HeadingRow,
            string.Create(CultureInfo.InvariantCulture, $"Tileset {library.Selected + 1}/{library.Count}: {tiles.Count} tiles"),
            heading);
        canvas.Write(layout.SourceLeft, layout.HeadingRow, " < ", UiColors.Button);
        canvas.Write(layout.SourceLeft + 4, layout.HeadingRow, " > ", UiColors.Button);
        canvas.Write(
            layout.SourceLeft + 8,
            layout.HeadingRow,
            string.Create(CultureInfo.InvariantCulture, $"Take from {ManagerSourceName}: {source.Count} tiles"),
            heading);

        DrawManagerGrid(layout, tiles, source: false, _managerTop, _session.Brush.Tile, _session.UsedTiles);
        DrawManagerGrid(layout, source, source: true, _managerSourceTop, selected: -1, used: source.Count);

        var brush = _session.Brush.Tile;
        foreach (var (button, column, row, label) in layout.Buttons())
        {
            var enabled = button switch
            {
                ManagerButton.MoveLeft => brush > 0,
                ManagerButton.MoveRight => brush < tiles.Count - 1,
                ManagerButton.Delete => tiles.Count > 1,
                ManagerButton.AddEmpty or ManagerButton.Duplicate => tiles.Count < Tileset.MaxTiles,
                ManagerButton.CopySet => library.Count < TilesetLibrary.MaxSets,
                ManagerButton.DeleteSet => library.Count > 1,
                _ => true,
            };
            canvas.Write(column, row, label, enabled ? UiColors.Button : UiColors.ButtonDim);
        }

        var hint = _managerDrag is { } dragged
            ? _managerDropTarget is { } target && target != dragged
                ? string.Create(CultureInfo.InvariantCulture, $"Release to move tile {dragged} to {target}.")
                : string.Create(CultureInfo.InvariantCulture, $"Drag tile {dragged} onto the tile whose place it takes.")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"Tile {brush}: {tiles[brush].Name}. Drag a tile to move it; Left/Right select, Delete deletes, wheel scrolls.");
        canvas.Write(layout.Left, layout.HintRow, hint, dim);
    }

    private void DrawManagerGrid(TilesetManagerLayout layout, Tileset tiles, bool source, int top, int selected, int used)
    {
        var number = new CellStyle(UiColors.Dim, UiColors.Panel);
        for (var i = 0; i < tiles.Count; i++)
        {
            if (layout.TileCell(source, i, top) is not var (column, row))
            {
                continue;
            }

            // Two cells a tile pixel; tiles past the count used are dimmed, as in the panel.
            var set = i < used ? UiColors.PixelSet : UiColors.Dim;
            var mask = tiles[i].Mask;
            for (var y = 0; y < mask.Height; y++)
            {
                for (var x = 0; x < mask.Width; x++)
                {
                    canvas.Write(column + (2 * x), row + y, "  ", new CellStyle(UiColors.Text, mask[x, y] ? set : UiColors.PixelClear));
                }
            }

            // While a tile is dragged, the number of the tile whose place it would take is marked.
            var target = !source && i == _managerDropTarget && i != _managerDrag;
            canvas.Write(
                column,
                row + mask.Height,
                target ? string.Create(CultureInfo.InvariantCulture, $"\u25B6{i}") : i.ToString(CultureInfo.InvariantCulture),
                i == selected || target ? UiColors.ButtonActive : number);
        }

        // The grid scrolls when it holds more rows than show; the marks say there is more above or below.
        if (top > 0)
        {
            canvas.Write((source ? layout.SourceLeft : layout.Left) + 12, layout.HeadingRow + 1, "▲ more", number);
        }

        if (top < layout.MaxTop(source))
        {
            canvas.Write((source ? layout.SourceLeft : layout.Left) + 12, layout.FirstButtonRow - 1, "▼ more", number);
        }
    }

    private void PressInManager(MouseEvent mouse, ScreenLayout screen)
    {
        if (mouse.Button != MouseButton.Left)
        {
            return;
        }

        var layout = ManagerLayout(screen);
        if (layout.TileAt(mouse.Column, mouse.Row, _managerTop, _managerSourceTop) is var (source, index))
        {
            RunSafely(() =>
            {
                if (source)
                {
                    var tile = ManagerSource[index];
                    var added = _session.AddTile(tile);
                    Say($"Tile {added} added, a copy of '{tile.Name}' from {ManagerSourceName}. Ctrl+Z takes it away.");
                    ShowManagerTile(added);
                }
                else
                {
                    _session.Brush = _session.Brush with { Tile = index };
                    _managerDrag = index;
                    _managerDropTarget = index;
                }
            });
            return;
        }

        if (layout.ButtonAt(mouse.Column, mouse.Row) is { } button)
        {
            RunSafely(() => PressManagerButton(button));
        }
    }

    private void PressManagerButton(ManagerButton button)
    {
        var brush = _session.Brush.Tile;
        switch (button)
        {
            case ManagerButton.Done:
                CloseManager();
                break;
            case ManagerButton.PreviousSet:
                Execute("tileset prev");
                break;
            case ManagerButton.NextSet:
                Execute("tileset next");
                break;
            case ManagerButton.PreviousSource or ManagerButton.NextSource:
                // The library's tilesets, then the built-in tiles and the built-in letters, going round.
                List<Guid?> sources = [.. _session.Library.Ids.Select(id => (Guid?)id), null, _lettersSource];
                var at = ManagerSourceIndex is var index and >= 0 ? index
                    : _managerSourceId == _lettersSource ? sources.Count - 1
                    : sources.Count - 2;
                var step = button == ManagerButton.NextSource ? 1 : -1;
                _managerSourceId = sources[(((at + step) % sources.Count) + sources.Count) % sources.Count];
                _managerSourceTop = 0;
                break;
            case ManagerButton.MoveLeft when brush > 0:
                Execute(string.Create(CultureInfo.InvariantCulture, $"tile move {brush} {brush - 1}"));
                break;
            case ManagerButton.MoveRight when brush < _session.Tiles.Count - 1:
                Execute(string.Create(CultureInfo.InvariantCulture, $"tile move {brush} {brush + 1}"));
                break;
            case ManagerButton.Edit:
                EditTile(brush);
                Say($"Editing tile {brush}. Click pixels to draw it; Esc or 'done' goes back to the manager.");
                break;
            case ManagerButton.AddEmpty:
                Execute("newtile");
                break;
            case ManagerButton.Duplicate:
                Execute(string.Create(CultureInfo.InvariantCulture, $"tile duplicate {brush}"));
                break;
            case ManagerButton.FlipHorizontal:
                Execute(string.Create(CultureInfo.InvariantCulture, $"tile flip {brush} h"));
                break;
            case ManagerButton.FlipVertical:
                Execute(string.Create(CultureInfo.InvariantCulture, $"tile flip {brush} v"));
                break;
            case ManagerButton.Invert:
                Execute(string.Create(CultureInfo.InvariantCulture, $"tile invert {brush}"));
                break;
            case ManagerButton.Clear:
                Execute(string.Create(CultureInfo.InvariantCulture, $"tile clear {brush}"));
                break;
            case ManagerButton.Delete:
                Execute(string.Create(CultureInfo.InvariantCulture, $"tile delete {brush}"));
                break;
            case ManagerButton.CopySet:
                Execute("tileset add");
                break;
            case ManagerButton.DeleteSet:
                Execute("tileset delete");
                break;
        }

        // A tile moved, copied or deleted can be scrolled out of the grid; the tile selected stays in view.
        ShowManagerTile(_session.Brush.Tile);
    }

    // Keys for the manager when the command line is empty and no tile is being edited: Left and Right select a tile, Delete deletes
    // it, Esc closes the manager.
    private bool HandleManagerKey(Key key)
    {
        var brush = _session.Brush.Tile;
        switch (key)
        {
            case Key.Escape:
                CloseManager();
                return true;
            case Key.Left or Key.Right:
                var tile = Math.Clamp(brush + (key == Key.Right ? 1 : -1), 0, _session.Tiles.Count - 1);
                _session.Brush = _session.Brush with { Tile = tile };
                ShowManagerTile(tile);
                return true;
            case Key.Delete:
                Execute(string.Create(CultureInfo.InvariantCulture, $"tile delete {brush}"));
                return true;
            default:
                return false;
        }
    }

    // While a tile is dragged, the tile under the pointer in the tileset shown is where it would go; elsewhere, nowhere.
    private void DragInManager(MouseEvent mouse, ScreenLayout screen)
    {
        if (_managerDrag is null)
        {
            return;
        }

        var layout = ManagerLayout(screen);
        _managerDropTarget = layout.TileAt(mouse.Column, mouse.Row, _managerTop, _managerSourceTop) is (false, var index) ? index : null;
    }

    // Releasing a dragged tile on another tile of the tileset shown moves it there, as one undo step; released anywhere else, the
    // drag is cancelled.
    private void DropInManager(MouseEvent mouse, ScreenLayout screen)
    {
        if (_managerOpen
            && _managerDrag is { } from
            && from < _session.Tiles.Count
            && ManagerLayout(screen).TileAt(mouse.Column, mouse.Row, _managerTop, _managerSourceTop) is (false, var to)
            && from != to)
        {
            Execute(string.Create(CultureInfo.InvariantCulture, $"tile move {from} {to}"));
        }

        _managerDrag = null;
        _managerDropTarget = null;
    }

    // Scrolls the left grid so a tile chosen with the keys is in view.
    private void ShowManagerTile(int tile)
    {
        var layout = ManagerLayout(Layout);
        var row = tile / layout.PerRow(source: false);
        _managerTop = Math.Max(0, Math.Clamp(_managerTop, row - Math.Max(1, layout.VisibleRows(source: false)) + 1, row));
    }

    private void ScrollManager(MouseEvent mouse, ScreenLayout screen)
    {
        var layout = ManagerLayout(screen);
        var step = -Math.Sign(mouse.WheelDelta);
        if (mouse.Column >= layout.SourceLeft)
        {
            _managerSourceTop = Math.Clamp(_managerSourceTop + step, 0, layout.MaxTop(source: true));
        }
        else
        {
            _managerTop = Math.Clamp(_managerTop + step, 0, layout.MaxTop(source: false));
        }
    }
}
