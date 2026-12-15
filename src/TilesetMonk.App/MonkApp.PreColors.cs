using System.Globalization;
using AsciiCanvas;

namespace TilesetMonk.App;

// The Pre tab's color changes: click a color of the picture, choose a new color in the color editor, and the samples near that
// color move toward it before the other preprocessing (ColorShift).
internal sealed partial class MonkApp
{
    // The selected change (Range changes it), and the range of a change not made yet.
    private int _selectedShift;
    private int _newShiftRange = ColorShift.DefaultRange;

    // The first canvas slot of the color changes' colors in the Pre tab: from and to of each, in order.
    private int _shiftFirst;

    // The preprocessing to show: the session's, with the color being chosen in the color editor tried in it.
    private Preprocessing PreviewSettings()
    {
        var settings = _session.Preprocessing;
        if (_colorEditor is not { Target: ColorEditorTarget.PictureColor } editor)
        {
            return settings;
        }

        var shifts = settings.Shifts;
        return editor.Index < shifts.Length
            ? settings with { Shifts = shifts.SetItem(editor.Index, shifts[editor.Index] with { To = editor.Current }) }
            : settings with { Shifts = shifts.Add(new ColorShift(editor.Original, editor.Current, _newShiftRange)) };
    }

    // The canvas palette in the Pre tab: the preview's colors, the colors of the color changes, and any color editor's swatches.
    private ColorPalette PreCanvasPalette(Palette preview, uint outline)
    {
        _shiftFirst = preview.Count;
        List<uint> extra = [];
        foreach (var shift in PreviewSettings().Shifts)
        {
            extra.Add(shift.From);
            extra.Add(shift.To);
        }

        _editorFirst = preview.Count + extra.Count;
        if (_colorEditor is { Target: ColorEditorTarget.PictureColor } editor)
        {
            extra.AddRange(editor.Colors());
        }

        return CanvasMapping.PaletteFor(preview, outline, [.. extra]);
    }

    private void DrawShifts(ScreenLayout layout)
    {
        var x0 = layout.PanelLeft;
        var dim = new CellStyle(UiColors.Dim, UiColors.Panel);
        var button = new CellStyle(UiColors.White, UiColors.Bar);
        var shifts = PreviewSettings().Shifts;
        var saved = _session.Preprocessing.Shifts.Length;
        canvas.Write(x0, layout.ShiftHeadingRow, "Color changes", new CellStyle(UiColors.Accent, UiColors.Panel));
        canvas.Write(x0 + 14, layout.ShiftHeadingRow, string.Create(CultureInfo.InvariantCulture, $"{saved}/{Preprocessing.MaxShifts}"), dim);
        canvas.Write(x0, layout.ShiftRangeRow, "Range", UiColors.Normal);
        canvas.Write(layout.PreMinusColumn, layout.ShiftRangeRow, " - ", button);
        canvas.Write(layout.PreMinusColumn + 4, layout.ShiftRangeRow, ShiftRange().ToString(CultureInfo.InvariantCulture).PadLeft(4), UiColors.Normal);
        canvas.Write(layout.PrePlusColumn, layout.ShiftRangeRow, " + ", button);
        if (shifts.IsEmpty)
        {
            canvas.Write(x0, layout.ShiftRow(0), "Click a color in the", dim);
            canvas.Write(x0, layout.ShiftRow(1), "view to change it.", dim);
            return;
        }

        for (var i = 0; i < shifts.Length; i++)
        {
            var row = layout.ShiftRow(i);
            var from = CellColor.FromIndex((byte)(_shiftFirst + (2 * i)));
            var to = CellColor.FromIndex((byte)(_shiftFirst + (2 * i) + 1));
            canvas.Write(x0, row, "  ", new CellStyle(UiColors.Text, from));
            canvas.Write(x0 + 2, row, ">", dim);
            canvas.Write(x0 + 3, row, "  ", new CellStyle(UiColors.Text, to));
            var selected = i == _selectedShift && i < saved;
            canvas.Write(x0 + 6, row, ColorMath.ToHex(shifts[i].To), selected ? new CellStyle(UiColors.Accent, UiColors.Panel) : UiColors.Normal);
            canvas.Write(x0 + 15, row, shifts[i].Range.ToString(CultureInfo.InvariantCulture).PadLeft(3), dim);
            if (i < saved)
            {
                canvas.Write(layout.ShiftRemoveColumn, row, " x ", button);
            }
        }
    }

    private void PressInShifts(MouseEvent mouse, ScreenLayout layout)
    {
        if (layout.ShiftRangeButtonAt(mouse.Column, mouse.Row) is { } direction)
        {
            var step = (mouse.Modifiers & KeyModifiers.Shift) != 0 ? 20 : 5;
            SetShiftRange(Math.Clamp(ShiftRange() + (direction * step), ColorShift.MinRange, ColorShift.MaxRange));
            return;
        }

        if (layout.ShiftAt(mouse.Column, mouse.Row) is not var (index, part) || index >= _session.Preprocessing.Shifts.Length)
        {
            return;
        }

        switch (part)
        {
            case ShiftPart.Remove:
                Execute(string.Create(CultureInfo.InvariantCulture, $"pre change delete {index + 1}"));
                break;
            case ShiftPart.Edit:
                _selectedShift = index;
                OpenPictureColorEditor(_session.Preprocessing.Shifts[index].To, index);
                break;
            default:
                _selectedShift = index;
                Say(string.Create(CultureInfo.InvariantCulture, $"Color change {index + 1} selected: Range changes how far around its color it reaches."));
                break;
        }
    }

    // A left-click on the preview: the picture's own color there (before preprocessing) opens the color editor for a new change.
    private void PickPictureColor(MouseEvent mouse, ScreenLayout layout)
    {
        var view = layout.View;
        var x = _viewX + mouse.Column - view.X;
        var y = (_viewY + mouse.Row - view.Y) * 2;
        if (_session.SourceColorAt(x, y) is not { } color)
        {
            return;
        }

        if (_session.Preprocessing.Shifts.Length >= Preprocessing.MaxShifts)
        {
            Say($"There are {Preprocessing.MaxShifts} color changes already, the most kept; remove one with x first.", error: true);
            return;
        }

        OpenPictureColorEditor(color, _session.Preprocessing.Shifts.Length);
    }

    // index is the change's place in the list: a new change gets the place after the last.
    private void OpenPictureColorEditor(uint color, int index)
    {
        _colorEditor = new ColorEditor(ColorEditorTarget.PictureColor, color, index);
        Say($"{ColorMath.ToHex(color)}: choose the new color; the view shows it. Enter uses it, Esc cancels; Range sets how far around it.");
    }

    private void UsePictureColor(ColorEditor editor)
    {
        var settings = _session.Preprocessing;
        var shifts = settings.Shifts;
        var shift = editor.Index < shifts.Length
            ? shifts[editor.Index] with { To = editor.Current }
            : new ColorShift(editor.Original, editor.Current, _newShiftRange);
        _session.Preprocessing = settings with
        {
            Shifts = editor.Index < shifts.Length ? shifts.SetItem(editor.Index, shift) : shifts.Add(shift),
        };
        _selectedShift = Math.Min(editor.Index, shifts.Length);
        Say($"{ColorMath.ToHex(shift.From)} becomes {ColorMath.ToHex(shift.To)} before the other steps. Process converts with it.");
    }

    // pre change <#from> <#to> [range] | pre change delete <n>
    private void ChangeCommand(string[] args)
    {
        // The list changes under an open picture color editor, whose index would then point at another change.
        ClosePictureColorEditor();

        var shifts = _session.Preprocessing.Shifts;
        if (Arg(args, 1, "pre change <#from> <#to> [range], or pre change delete <n>").Equals("delete", StringComparison.OrdinalIgnoreCase))
        {
            if (shifts.IsEmpty)
            {
                throw new InvalidOperationException("There are no color changes to delete.");
            }

            var number = Number(Arg(args, 2, "pre change delete <n>"), 1, shifts.Length);
            _session.Preprocessing = _session.Preprocessing with { Shifts = shifts.RemoveAt(number - 1) };
            _selectedShift = Math.Clamp(_selectedShift, 0, Math.Max(0, shifts.Length - 2));
            Say(string.Create(CultureInfo.InvariantCulture, $"Color change {number} removed. Process converts without it."));
            return;
        }

        if (shifts.Length >= Preprocessing.MaxShifts)
        {
            throw new InvalidOperationException($"There are {Preprocessing.MaxShifts} color changes already, the most kept.");
        }

        var from = HexArgument(Arg(args, 1, "pre change <#from> <#to> [range]"));
        var to = HexArgument(Arg(args, 2, "pre change <#from> <#to> [range]"));
        var range = args.Length > 3 ? Number(args[3], ColorShift.MinRange, ColorShift.MaxRange) : _newShiftRange;
        _session.Preprocessing = _session.Preprocessing with { Shifts = shifts.Add(new ColorShift(from, to, range)) };
        _selectedShift = shifts.Length;
        Say($"{ColorMath.ToHex(from)} becomes {ColorMath.ToHex(to)} before the other steps. Process converts with it.");
    }

    private void ClosePictureColorEditor()
    {
        if (_colorEditor is { Target: ColorEditorTarget.PictureColor })
        {
            _colorEditor = null;
        }
    }

    private static uint HexArgument(string text) =>
        ColorMath.TryParseHex(text, out var color) ? color : throw new FormatException($"'{text}' is not a #rrggbb color.");

    // The range Range shows and changes: of a new change while the color editor makes one, else of the selected change.
    private int ShiftRange()
    {
        var shifts = _session.Preprocessing.Shifts;
        var makingNew = _colorEditor is { Target: ColorEditorTarget.PictureColor } editor && editor.Index >= shifts.Length;
        return !makingNew && _selectedShift < shifts.Length ? shifts[_selectedShift].Range : _newShiftRange;
    }

    private void SetShiftRange(int range)
    {
        var shifts = _session.Preprocessing.Shifts;
        var makingNew = _colorEditor is { Target: ColorEditorTarget.PictureColor } editor && editor.Index >= shifts.Length;
        if (makingNew || _selectedShift >= shifts.Length)
        {
            _newShiftRange = range;
            Say(string.Create(CultureInfo.InvariantCulture, $"Range {range} for the next color change."));
            return;
        }

        _session.Preprocessing = _session.Preprocessing with
        {
            Shifts = shifts.SetItem(_selectedShift, shifts[_selectedShift] with { Range = range }),
        };
        Say(string.Create(CultureInfo.InvariantCulture, $"Color change {_selectedShift + 1}: range {range}. Process converts with it."));
    }
}
