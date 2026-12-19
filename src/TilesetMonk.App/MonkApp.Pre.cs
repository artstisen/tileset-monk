using System.Globalization;
using AsciiCanvas;

namespace TilesetMonk.App;

// The panel's Pre tab: the preprocessing of the picture, and a preview of the samples the tiles are fitted to.
public sealed partial class MonkApp
{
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

    // The samples of the preview as last shown, the picture made of them, and why there is none.
    private RgbImage? _previewSamples;
    private CanvasPicture? _previewPicture;
    private RgbImage? _shownSamples;

    // The samples the preview picture holds: all of them, or for samples wider or higher than a picture can be, a part around
    // the view.
    private (int Column, int Row, int Columns, int Rows) _previewRegion;
    private string? _previewError;

    private void SwitchTab(PanelTab tab)
    {
        if (tab == _tab)
        {
            return;
        }

        // Each tab closes the other's editors.
        _colorEditor = null;
        if (tab != PanelTab.Tiles)
        {
            _editingTile = null;
        }

        ShowTab(tab);
        Say(tab switch
        {
            PanelTab.Tiles => "Tiles.",
            PanelTab.Out => "Out: drag the frame over what to export; the drawing itself is not cropped.",
            PanelTab.Pixel => "Pixel: draw pixels over the tiles; the tiles stay as they are.",
            _ when _session.SourceImage is null => "Pre: open a picture first.",
            _ => "Pre: change the tones, or click the view to change a color; then Process. Ctrl+drag scrolls.",
        });
    }

    // The tabs share the zoom and the scroll: a sample is a tile pixel, so all show the same part of the
    // picture.
    private void ShowTab(PanelTab tab)
    {
        // The status bar's readout is a cell in the Tiles tab and a pixel in the Pixel tab.
        _hover = null;
        _tab = tab;
        if (tab != PanelTab.Pixel)
        {
            _stamp = null;
            _stampShown = null;
        }

        ClampDrawing();
    }

    // A part of the samples small enough for a picture: at most CanvasPicture.MaxSize a side from its corner.
    private static (int Column, int Row, int Columns, int Rows) FitPicture((int Column, int Row, int Columns, int Rows) region) =>
        (region.Column, region.Row, Math.Min(region.Columns, CanvasPicture.MaxSize), Math.Min(region.Rows, CanvasPicture.MaxSize));

    private static CanvasPicture PictureOf(RgbImage samples, (int Column, int Row, int Columns, int Rows) region)
    {
        if (region == (0, 0, samples.Width, samples.Height))
        {
            return new CanvasPicture(samples.Width, samples.Height, samples.Pixels);
        }

        var pixels = new uint[region.Columns * region.Rows];
        var source = samples.Pixels;
        for (var y = 0; y < region.Rows; y++)
        {
            source.Slice(((region.Row + y) * samples.Width) + region.Column, region.Columns).CopyTo(pixels.AsSpan(y * region.Columns));
        }

        return new CanvasPicture(region.Columns, region.Rows, pixels);
    }

    private RgbImage? UpdatePreview()
    {
        try
        {
            _previewSamples = _session.PreviewSamples(PreviewSettings());
            _previewError = null;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            _previewSamples = null;
            _previewError = ex.Message;
        }

        return _previewSamples;
    }

    // The samples as a picture under the view, one pixel a sample, with the drawing's zoom and scroll: exact colors and square
    // pixels.
    private void DrawPreview(ScreenLayout layout)
    {
        var view = layout.View;
        using var clip = canvas.PushClip(view);
        canvas.Fill(view, ' ', new CellStyle(UiColors.Dim, UiColors.Void));
        if (UpdatePreview() is not { } samples)
        {
            var text = _previewError is { } error ? $"No preview: {error}" : "Open a picture to see it here: open <picture>";
            canvas.Write(view.X + 1, view.Y + 1, text, new CellStyle(_previewError is null ? UiColors.Text : UiColors.Error, UiColors.Panel));
            return;
        }

        var all = (0, 0, samples.Width, samples.Height);
        var fits = samples.Width <= CanvasPicture.MaxSize && samples.Height <= CanvasPicture.MaxSize;
        var visible = _drawing.VisibleCells(view, CellSizeNow(), 1, 1, samples.Width, samples.Height);
        if (_previewPicture is null || !ReferenceEquals(samples, _shownSamples) || !Holds(_previewRegion, fits ? all : visible))
        {
            _previewRegion = fits ? all : FitPicture(AroundView(visible, samples.Width, samples.Height));
            _previewPicture = PictureOf(samples, _previewRegion);
            _shownSamples = samples;
        }

        canvas.PictureLayer = new PictureLayer(
            _previewPicture,
            view,
            _drawing.Zoom,
            _drawing.ScrollX - _previewRegion.Column,
            _drawing.ScrollY - _previewRegion.Row);
    }

    private void DrawPrePanel(ScreenLayout layout)
    {
        var x0 = layout.PanelLeft;
        var heading = new CellStyle(UiColors.Accent, UiColors.Panel);
        var dim = new CellStyle(UiColors.Dim, UiColors.Panel);
        var button = UiColors.Button;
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
            DrawStepper(layout, row, setting == PreSetting.Saturation ? "Sat" : setting.ToString(), shown, value == 0 ? dim : UiColors.Normal);
        }

        var on = UiColors.ButtonActive;
        canvas.Write(x0, layout.PreModeRow, " Invert ", settings.Invert ? on : button);
        canvas.Write(
            layout.PreModeColumn,
            layout.PreModeRow,
            settings.Mode switch { ColorMode.Gray => " Gray ", ColorMode.BlackWhite => " B&W ", _ => " Color " },
            settings.Mode == ColorMode.Color ? button : on);
        var hasPicture = _session.SourceImage is not null;
        canvas.Write(x0, layout.PreActionRow, " Reset ", settings.IsNone ? UiColors.ButtonDim : button);
        canvas.Write(
            layout.PreProcessColumn,
            layout.PreActionRow,
            " Process ",
            hasPicture ? UiColors.ButtonActive : UiColors.ButtonDim);
        canvas.Write(x0, layout.GenerateHeadingRow, "Generate tiles", heading);
        foreach (var (row, label, value) in new[] { (layout.GenerateCountRow, "Tiles", _generateCount), (layout.GenerateVarietyRow, "Variety", _generateVariety) })
        {
            DrawStepper(layout, row, label, value.ToString(CultureInfo.InvariantCulture), UiColors.Normal);
        }

        canvas.Write(
            x0,
            layout.GenerateButtonRow,
            " Generate ",
            hasPicture ? UiColors.ButtonActive : UiColors.ButtonDim);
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

    // A row of the Pre tab: a label, -, the value right-aligned in 4 columns, and +.
    private void DrawStepper(ScreenLayout layout, int row, string label, string value, CellStyle valueStyle)
    {
        canvas.Write(layout.PanelLeft, row, label, UiColors.Normal);
        canvas.Write(layout.PreMinusColumn, row, " - ", UiColors.Button);
        canvas.Write(layout.PreMinusColumn + 4, row, value.PadLeft(4), valueStyle);
        canvas.Write(layout.PrePlusColumn, row, " + ", UiColors.Button);
    }

    private void DrawTabs(ScreenLayout layout)
    {
        var active = UiColors.ButtonActive;
        var inactive = UiColors.Button;
        canvas.Write(layout.PreTabColumn, layout.TabRow, " Pre ", _tab == PanelTab.Pre ? active : inactive);
        canvas.Write(layout.TilesTabColumn, layout.TabRow, " Tiles ", _tab == PanelTab.Tiles ? active : inactive);
        canvas.Write(layout.PixelTabColumn, layout.TabRow, " Pixel ", _tab == PanelTab.Pixel ? active : inactive);
        canvas.Write(layout.OutTabColumn, layout.TabRow, " Out ", _tab == PanelTab.Out ? active : inactive);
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
        SetPre(setting, Number(Arg(args, 1, $"pre {args[0].ToLowerInvariant()} <n>"), LowestOf(setting), Preprocessing.MaxTone));
    }

    private void SetPre(PreSetting setting, int value)
    {
        value = Math.Clamp(value, LowestOf(setting), Preprocessing.MaxTone);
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

    // Sharpening goes from 0; the tones, contrast and saturation from -100.
    private static int LowestOf(PreSetting setting) => setting == PreSetting.Sharpen ? 0 : -Preprocessing.MaxTone;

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

        // Pixels are kept, but for those outside a smaller drawing: the tiles shown can be smaller than those of the drawing.
        var cuts = _session.ReconvertCutsPixels();
        if (!_session.HasUnsavedEdits && !cuts)
        {
            RunSafely(Process);
            return;
        }

        const string question = "Convert the picture again with the tileset shown? Any unsaved changes are lost. y/n";
        Ask(cuts ? $"Pixels outside the new drawing are cut off. {question}" : question, Process, "Not converted.");
    }
}
