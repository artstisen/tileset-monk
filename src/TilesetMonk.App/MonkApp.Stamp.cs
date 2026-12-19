using System.Globalization;
using AsciiCanvas;

namespace TilesetMonk.App;

// Stamping a small picture onto the pixel layer, in the Pixel tab: it follows the mouse until Esc, and each click puts it down.
public sealed partial class MonkApp
{
    private static readonly string[] _stampHints =
    [
        "Click or Enter: stamp",
        "Arrows: move one pixel",
        "Shift+arrows: move ten",
        "M or Ctrl+L drag scroll",
        "Esc or R: no more stamps",
    ];

    private PixelStamp? _stamp;

    // Where the stamp's top-left corner is, and the tile pixel under the pointer when the mouse put it there: the arrow keys move it
    // from there, until the pointer goes to another pixel.
    private (int X, int Y) _stampAt;
    private (int X, int Y)? _stampPointer;

    // The pixel layer with the stamp on it, made for a layer and a place of the stamp.
    private (PixelLayer Layer, PixelStamp Stamp, (int X, int Y) At, PixelLayer Shown)? _stampShown;

    private void LoadStamp(string path)
    {
        var stamp = PixelStamp.Load(path);
        var pixels = _session.Document.Pixels;
        if (stamp.Width > pixels.Width || stamp.Height > pixels.Height)
        {
            throw new InvalidDataException(
                $"The picture is {stamp.Width} x {stamp.Height} pixels, larger than the drawing ({pixels.Width} x {pixels.Height}); a stamp is put down pixel for pixel.");
        }

        SwitchTab(PanelTab.Pixel);
        _stamp = stamp;
        _stampPointer = null;

        // In the middle of what the view shows of the drawing, which can be smaller than the view.
        var (column, row, columns, rows) = _drawing.VisibleCells(Layout.View, CellSizeNow(), 1, 1, pixels.Width, pixels.Height);
        CenterStamp((column + (columns / 2), row + (rows / 2)));
        var name = Path.GetFileName(path);
        Say(stamp.Scale == 1
            ? $"{name}, {stamp.Width} x {stamp.Height} pixels: click to stamp it, arrows move it; Esc ends."
            : $"{name}, {stamp.Width} x {stamp.Height} pixels (it was saved {stamp.Scale} times as large): click to stamp it, arrows move it; Esc ends.");
    }

    private void CenterStamp((int X, int Y) pixel)
    {
        if (_stamp is { } stamp)
        {
            _stampAt = (pixel.X - (stamp.Width / 2), pixel.Y - (stamp.Height / 2));
        }
    }

    // The stamp follows the pointer, but stays where the arrow keys moved it while the pointer is on the same pixel.
    private void MoveStampTo((int X, int Y) pixel)
    {
        if (_stampPointer != pixel)
        {
            _stampPointer = pixel;
            CenterStamp(pixel);
        }
    }

    private void PutStampDown()
    {
        if (_stamp is { } stamp)
        {
            var changed = _session.DrawPixels(stamp.At(_stampAt.X, _stampAt.Y), checkpoint: true);
            Say(changed
                ? string.Create(CultureInfo.InvariantCulture, $"Stamped at {_stampAt.X},{_stampAt.Y}. Click for another one; Ctrl+Z undoes it, Esc ends.")
                : "Nothing changed here.");
        }
    }

    private void EndStamp()
    {
        DropStamp();
        Say("No more stamps.");
    }

    private bool HandleStampKey(Key key, bool shift)
    {
        var step = shift ? 10 : 1;
        switch (key)
        {
            case Key.Enter:
                PutStampDown();
                return true;
            case Key.Escape:
                EndStamp();
                return true;
            case Key.Left or Key.Right:
                _stampAt.X += key == Key.Right ? step : -step;
                break;
            case Key.Up or Key.Down:
                _stampAt.Y += key == Key.Down ? step : -step;
                break;
            default:
                return false;
        }

        Say(string.Create(CultureInfo.InvariantCulture, $"Stamp at {_stampAt.X},{_stampAt.Y}; Enter stamps it."));
        return true;
    }

    // The pixel layer to show while a stamp is moved: with the stamp on it. Null to show the drawing's as it is.
    private PixelLayer? LayerWithStamp()
    {
        if (_stamp is not { } stamp)
        {
            return null;
        }

        // The same layer object while nothing moves, so the picture is not drawn again.
        var layer = _session.Document.Pixels;
        if (_stampShown is { } shown && ReferenceEquals(shown.Layer, layer) && ReferenceEquals(shown.Stamp, stamp) && shown.At == _stampAt)
        {
            return shown.Shown;
        }

        var with = layer.With(stamp.At(_stampAt.X, _stampAt.Y));
        _stampShown = (layer, stamp, _stampAt, with);
        return with;
    }

    private void DropStamp()
    {
        _stamp = null;
        _stampShown = null;
    }
}
