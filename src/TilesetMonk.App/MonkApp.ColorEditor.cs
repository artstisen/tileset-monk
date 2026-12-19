using System.Globalization;
using AsciiCanvas;

namespace TilesetMonk.App;

// The color editor over the drawing (ColorEditor, ColorEditorLayout).
public sealed partial class MonkApp
{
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

    private void DrawColorEditor(ScreenLayout layout, ColorEditor editor)
    {
        var palette = _session.Colors;
        var paletteCount = EditorPaletteCount(editor);
        var place = ColorEditorLayout.For(layout.View, paletteCount);
        var text = UiColors.Normal;
        var dim = UiColors.Hint;
        var heading = UiColors.Heading;
        var first = _editorFirst;
        CellColor Slot(int slot) => CellColor.FromIndex((byte)(first + slot));

        using var clip = canvas.PushClip(layout.View);
        canvas.Box(place.Box, BoxStyle.SingleLine, UiColors.Heading, fill: true);
        var title = editor.Target switch
        {
            ColorEditorTarget.PaletteColor => string.Create(CultureInfo.InvariantCulture, $"Color {editor.Index}"),
            ColorEditorTarget.Outline => "Outline color",
            ColorEditorTarget.PictureColor => "Picture color",
            _ => "Canvas color",
        };
        canvas.Write(place.Left, place.Top, title, heading);
        canvas.Write(place.Done.X, place.Done.Y, " Done ", UiColors.ButtonActive);
        canvas.Write(place.Left, place.Top + 2, $"Old {ColorMath.ToHex(editor.Original)}", dim);
        canvas.Write(place.New.X, place.Top + 2, $"New {ColorMath.ToHex(editor.Current)}", text);
        canvas.Fill(place.Old, ' ', new CellStyle(UiColors.Text, Slot(0)));
        canvas.Fill(place.New, ' ', new CellStyle(UiColors.Text, Slot(1)));
        canvas.Write(
            place.Hex.X,
            place.Hex.Y,
            " Hex ",
            _hexInput ? UiColors.ButtonActive : UiColors.Button);
        if (paletteCount > 0)
        {
            canvas.Write(place.Left, place.PaletteTop - 1, "Palette: start from a color", dim);
            for (var i = 0; i < palette.Count; i++)
            {
                var (column, row) = place.PaletteSwatch(i);
                canvas.Write(column, row, "  ", new CellStyle(UiColors.Text, CellColor.FromIndex((byte)i)));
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
        canvas.Write(place.Left, place.HintsTop + 1, "Done/Enter: use. Esc: cancel", dim);
    }

    // Black or white, whichever stands out on the color.
    private static CellColor InkFor(uint color) =>
        ColorMath.Distance(color, 0) > ColorMath.Distance(color, 0xFFFFFF) ? UiColors.Black : UiColors.White;
}
