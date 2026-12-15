using System.Globalization;
using System.Text;
using AsciiCanvas;

namespace TilesetMonk.App;

// The panel's Pre tab: the preprocessing of the picture, and a preview of the samples the tiles are fitted to.
internal sealed partial class MonkApp
{
    // The preview has at most this many colors: the canvas palette holds the document's 240, less room for the interface, the
    // colors of the color changes (16) and, while the color editor is open, its 58 swatches.
    private const int PreviewColors = 200;
    private const int PreviewColorsWhileEditing = 160;

    private static readonly string[] _preHints =
    [
        "Click the view: change a",
        "color of the picture.",
        "Ctrl+drag, wheel: scroll.",
        "B&W: Mid moves the split.",
        "- and + step 5, Shift 20.",
    ];

    private const int GenerateMinCount = 4;
    private const int GenerateMaxCount = 64;

    private PanelTab _tab = PanelTab.Tiles;
    private int _generateCount = 16;
    private int _generateVariety = 2;

    // The preview as last built: the samples it was made from, its colors, and a color index for each sample.
    private RgbImage? _previewSamples;
    private Palette? _previewPalette;
    private byte[] _previewIndexes = [];
    private int _previewColorCount;
    private string? _previewError;

    private void SwitchTab(PanelTab tab)
    {
        if (tab == _tab)
        {
            return;
        }

        // Each tab closes the other's editors.
        _colorEditor = null;
        if (tab == PanelTab.Pre)
        {
            _editingTile = null;
        }

        ShowTab(tab);
        Say(tab == PanelTab.Pre
            ? _session.SourceImage is null
                ? "Pre: open a picture first."
                : "Pre: change the tones, or click the view to change a color; then Process. Ctrl+drag scrolls."
            : "Tiles.");
    }

    // Shows a tab, with the view on about the same part of the picture (a cell is 3 samples wide and 2.5 screen cells high in the
    // preview).
    private void ShowTab(PanelTab tab)
    {
        var tiles = _session.Tiles;
        if (tab == PanelTab.Pre)
        {
            _viewX *= tiles.Width;
            _viewY = _viewY * tiles.Height / 2;
        }
        else
        {
            _viewX /= tiles.Width;
            _viewY = _viewY * 2 / tiles.Height;
        }

        _tab = tab;
        ClampView();
    }

    // The preview's size on the screen, in cells, or null when there is none.
    private (int Columns, int Rows)? PreviewSize() =>
        UpdatePreview() is { } samples ? (samples.Width, (samples.Height + 1) / 2) : null;

    private RgbImage? UpdatePreview()
    {
        RgbImage? samples;
        try
        {
            samples = _session.PreviewSamples(PreviewSettings());
            _previewError = null;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            _previewError = ex.Message;
            samples = null;
        }

        var colorCount = _colorEditor is { Target: ColorEditorTarget.PictureColor } ? PreviewColorsWhileEditing : PreviewColors;
        if (samples is null || (ReferenceEquals(samples, _previewSamples) && colorCount == _previewColorCount))
        {
            return samples;
        }

        var pixels = samples.Pixels;
        var palette = PaletteFitter.Fit(pixels, colorCount);
        var indexes = new byte[pixels.Length];
        Dictionary<uint, byte> nearest = [];
        for (var i = 0; i < pixels.Length; i++)
        {
            if (!nearest.TryGetValue(pixels[i], out var index))
            {
                index = palette.Nearest(pixels[i]);
                nearest[pixels[i]] = index;
            }

            indexes[i] = index;
        }

        _previewSamples = samples;
        _previewColorCount = colorCount;
        _previewPalette = palette;
        _previewIndexes = indexes;
        return samples;
    }

    // Two samples a screen cell, one above the other: the upper half block in the upper color on the lower color.
    private void DrawPreview(ScreenLayout layout)
    {
        var view = layout.View;
        var outside = new CellStyle(UiColors.Dim, UiColors.Void);
        canvas.Fill(view, ' ', outside);
        if (UpdatePreview() is not { } samples)
        {
            var text = _previewError is { } error ? $"No preview: {error}" : "Open a picture to see it here: open <picture>";
            canvas.Write(view.X + 1, view.Y + 1, text, new CellStyle(_previewError is null ? UiColors.Text : UiColors.Error, UiColors.Void));
            return;
        }

        var upperHalf = new Rune(0x2580);
        for (var row = 0; row < view.Height; row++)
        {
            var top = (_viewY + row) * 2;
            if (top >= samples.Height)
            {
                break;
            }

            for (var column = 0; column < view.Width; column++)
            {
                var x = _viewX + column;
                if (x >= samples.Width)
                {
                    break;
                }

                var upper = CellColor.FromIndex(_previewIndexes[(top * samples.Width) + x]);
                var lower = top + 1 < samples.Height ? CellColor.FromIndex(_previewIndexes[((top + 1) * samples.Width) + x]) : UiColors.Void;
                canvas.SetCell(view.X + column, view.Y + row, upperHalf, new CellStyle(upper, lower));
            }
        }
    }

    private void DrawPrePanel(ScreenLayout layout)
    {
        var x0 = layout.PanelLeft;
        var heading = new CellStyle(UiColors.Accent, UiColors.Panel);
        var dim = new CellStyle(UiColors.Dim, UiColors.Panel);
        var button = new CellStyle(UiColors.White, UiColors.Bar);
        var settings = _session.Preprocessing;
        var size = _previewSamples is { } samples && _session.SourceImage is not null
            ? string.Create(CultureInfo.InvariantCulture, $" {samples.Width}x{samples.Height}")
            : string.Empty;
        canvas.Write(x0, layout.PreHeadingRow, "Preprocess", heading);
        canvas.Write(x0 + 10, layout.PreHeadingRow, size, dim);
        foreach (var setting in Enum.GetValues<PreSetting>())
        {
            var row = layout.PreRow(setting);
            var value = ValueOf(settings, setting);
            var shown = setting == PreSetting.Sharpen || value <= 0
                ? value.ToString(CultureInfo.InvariantCulture)
                : string.Create(CultureInfo.InvariantCulture, $"+{value}");
            canvas.Write(x0, row, setting == PreSetting.Saturation ? "Sat" : setting.ToString(), UiColors.Normal);
            canvas.Write(layout.PreMinusColumn, row, " - ", button);
            canvas.Write(layout.PreMinusColumn + 4, row, shown.PadLeft(4), value == 0 ? dim : UiColors.Normal);
            canvas.Write(layout.PrePlusColumn, row, " + ", button);
        }

        var on = new CellStyle(UiColors.Black, UiColors.Accent);
        canvas.Write(x0, layout.PreModeRow, " Invert ", settings.Invert ? on : button);
        canvas.Write(
            layout.PreModeColumn,
            layout.PreModeRow,
            settings.Mode switch { ColorMode.Gray => " Gray ", ColorMode.BlackWhite => " B&W ", _ => " Color " },
            settings.Mode == ColorMode.Color ? button : on);
        var hasPicture = _session.SourceImage is not null;
        canvas.Write(x0, layout.PreActionRow, " Reset ", settings.IsNone ? new CellStyle(UiColors.Dim, UiColors.Bar) : button);
        canvas.Write(
            layout.PreProcessColumn,
            layout.PreActionRow,
            " Process ",
            hasPicture ? new CellStyle(UiColors.Black, UiColors.Accent) : new CellStyle(UiColors.Dim, UiColors.Bar));
        canvas.Write(x0, layout.GenerateHeadingRow, "Generate tiles", heading);
        foreach (var (row, label, value) in new[] { (layout.GenerateCountRow, "Tiles", _generateCount), (layout.GenerateVarietyRow, "Variety", _generateVariety) })
        {
            canvas.Write(x0, row, label, UiColors.Normal);
            canvas.Write(layout.PreMinusColumn, row, " - ", button);
            canvas.Write(layout.PreMinusColumn + 4, row, value.ToString(CultureInfo.InvariantCulture).PadLeft(4), UiColors.Normal);
            canvas.Write(layout.PrePlusColumn, row, " + ", button);
        }

        canvas.Write(
            x0,
            layout.GenerateButtonRow,
            " Generate ",
            hasPicture ? new CellStyle(UiColors.Black, UiColors.Accent) : new CellStyle(UiColors.Dim, UiColors.Bar));
        DrawShifts(layout);
        if (!hasPicture)
        {
            canvas.Write(x0, layout.PreHintsTop, "Open a picture first:", UiColors.Normal);
            canvas.Write(x0, layout.PreHintsTop + 1, "open <picture>", dim);
            return;
        }

        for (var i = 0; i < _preHints.Length; i++)
        {
            canvas.Write(x0, layout.PreHintsTop + i, _preHints[i], dim);
        }
    }

    private void DrawTabs(ScreenLayout layout)
    {
        var active = new CellStyle(UiColors.Black, UiColors.Accent);
        var inactive = new CellStyle(UiColors.White, UiColors.Bar);
        canvas.Write(layout.PreTabColumn, layout.TabRow, " Pre ", _tab == PanelTab.Pre ? active : inactive);
        canvas.Write(layout.TilesTabColumn, layout.TabRow, " Tiles ", _tab == PanelTab.Tiles ? active : inactive);
    }

    private void PressInPrePanel(MouseEvent mouse, ScreenLayout layout)
    {
        if (layout.PreButtonAt(mouse.Column, mouse.Row) is var (setting, direction))
        {
            var step = (mouse.Modifiers & KeyModifiers.Shift) != 0 ? 20 : 5;
            SetPre(setting, ValueOf(_session.Preprocessing, setting) + (direction * step));
            return;
        }

        if (layout.IsPreReset(mouse.Column, mouse.Row))
        {
            Execute("pre reset");
            return;
        }

        if (layout.IsPreProcess(mouse.Column, mouse.Row))
        {
            Execute("process");
            return;
        }

        if (layout.GenerateButtonAt(mouse.Column, mouse.Row) is { } generateStep)
        {
            var shift = (mouse.Modifiers & KeyModifiers.Shift) != 0;
            if (mouse.Row == layout.GenerateCountRow)
            {
                _generateCount = Math.Clamp(_generateCount + (generateStep * (shift ? 4 : 1)), GenerateMinCount, GenerateMaxCount);
                Say(string.Create(CultureInfo.InvariantCulture, $"Generate up to {_generateCount} tiles."));
            }
            else
            {
                _generateVariety = Math.Clamp(_generateVariety + generateStep, 1, TileGenerator.MaxVariety);
                Say(string.Create(CultureInfo.InvariantCulture, $"Generated tiles differ by at least {_generateVariety} pixels."));
            }

            return;
        }

        if (layout.IsGenerate(mouse.Column, mouse.Row))
        {
            Execute("generate");
            return;
        }

        if (layout.IsPreInvert(mouse.Column, mouse.Row))
        {
            Execute(_session.Preprocessing.Invert ? "pre invert off" : "pre invert on");
            return;
        }

        if (layout.IsPreMode(mouse.Column, mouse.Row))
        {
            Execute(_session.Preprocessing.Mode switch { ColorMode.Color => "pre gray", ColorMode.Gray => "pre bw", _ => "pre color" });
            return;
        }

        PressInShifts(mouse, layout);
    }

    // pre [dark|mid|bright|contrast|saturation|sharpen <n> | invert on|off | color|gray|bw | change ... | range <n> | reset]; pre alone
    // shows the Pre tab.
    private void PreCommand(string[] args)
    {
        SwitchTab(PanelTab.Pre);
        if (args.Length == 0)
        {
            return;
        }

        var settings = _session.Preprocessing;
        switch (args[0].ToLowerInvariant())
        {
            case "reset":
                ClosePictureColorEditor();
                _session.Preprocessing = default;
                Say("Preprocessing reset: nothing is changed. Process converts again.");
                return;
            case "invert":
                var invert = Arg(args, 1, "pre invert on|off").ToLowerInvariant() switch
                {
                    "on" => true,
                    "off" => false,
                    _ => throw new FormatException("Usage: pre invert on|off."),
                };
                _session.Preprocessing = settings with { Invert = invert };
                Say(invert ? "Invert on: a negative of the picture. Process converts with it." : "Invert off.");
                return;
            case "color" or "gray" or "bw":
                var mode = args[0].ToLowerInvariant() switch { "gray" => ColorMode.Gray, "bw" => ColorMode.BlackWhite, _ => ColorMode.Color };
                _session.Preprocessing = settings with { Mode = mode };
                Say(mode switch
                {
                    ColorMode.Gray => "Gray: the picture without colors. Process converts with it.",
                    ColorMode.BlackWhite => "Black and white, split at the middle lightness; Mid moves the split. Process converts with it.",
                    _ => "Colors kept.",
                });
                return;
            case "change":
                ChangeCommand(args);
                return;
            case "range":
                SetShiftRange(Number(Arg(args, 1, "pre range <n>"), ColorShift.MinRange, ColorShift.MaxRange));
                return;
        }

        var setting = args[0].ToLowerInvariant() switch
        {
            "dark" => PreSetting.Dark,
            "mid" => PreSetting.Mid,
            "bright" => PreSetting.Bright,
            "contrast" => PreSetting.Contrast,
            "saturation" or "sat" => PreSetting.Saturation,
            "sharpen" => PreSetting.Sharpen,
            _ => throw new FormatException(
                "Usage: pre dark|mid|bright|contrast|saturation|sharpen <n>, pre invert on|off, pre color|gray|bw, pre change, pre range <n>, pre reset."),
        };
        var low = setting == PreSetting.Sharpen ? 0 : -Preprocessing.MaxTone;
        SetPre(setting, Number(Arg(args, 1, $"pre {args[0].ToLowerInvariant()} <n>"), low, Preprocessing.MaxTone));
    }

    private void SetPre(PreSetting setting, int value)
    {
        var low = setting == PreSetting.Sharpen ? 0 : -Preprocessing.MaxTone;
        value = Math.Clamp(value, low, Preprocessing.MaxTone);
        var settings = _session.Preprocessing;
        _session.Preprocessing = setting switch
        {
            PreSetting.Dark => settings with { Dark = value },
            PreSetting.Mid => settings with { Mid = value },
            PreSetting.Bright => settings with { Bright = value },
            PreSetting.Contrast => settings with { Contrast = value },
            PreSetting.Saturation => settings with { Saturation = value },
            _ => settings with { Sharpen = value },
        };
        Say(string.Create(CultureInfo.InvariantCulture, $"{setting} {value}. Process converts the picture with it."));
    }

    private static int ValueOf(Preprocessing settings, PreSetting setting) => setting switch
    {
        PreSetting.Dark => settings.Dark,
        PreSetting.Mid => settings.Mid,
        PreSetting.Bright => settings.Bright,
        PreSetting.Contrast => settings.Contrast,
        PreSetting.Saturation => settings.Saturation,
        _ => settings.Sharpen,
    };

    // generate [count [variety]]: a tileset made for the picture, added and selected.
    private void Generate(string[] args)
    {
        if (args.Length > 0)
        {
            _generateCount = Number(args[0], GenerateMinCount, GenerateMaxCount);
        }

        if (args.Length > 1)
        {
            _generateVariety = Number(args[1], 1, TileGenerator.MaxVariety);
        }

        Say("Generating tiles...");
        Draw();
        var tileset = _session.GenerateTileset(_generateCount, _generateVariety);
        var fewer = tileset.Count < _generateCount ? " (the picture has fewer different shapes)" : string.Empty;
        Say(string.Create(
            CultureInfo.InvariantCulture,
            $"Tileset {_session.Library.Selected + 1} generated: {tileset.Count} tiles{fewer}. Process converts with it; Ctrl+Z removes it."));
    }

    // Converts the picture again with the tileset shown and the preprocessing (Process in the Pre tab, Render in the Tiles tab);
    // asks first when that would lose unsaved changes, as Resample does.
    private void AskProcess()
    {
        if (_session.SourceImage is null)
        {
            Say("Open a picture first: open <picture>.", error: true);
            return;
        }

        void Process()
        {
            Say("Converting...");
            Draw();
            _session.Reconvert();
            DocumentReplaced();
            SwitchTab(PanelTab.Tiles);
            Say($"Converted with the tileset shown: {Describe()}. Ctrl+Z brings the earlier tiles back.");
        }

        if (!_session.HasUnsavedEdits)
        {
            RunSafely(Process);
            return;
        }

        Ask("Convert the picture again with the tileset shown? Any unsaved changes are lost. y/n", Process, "Not converted.");
    }
}
