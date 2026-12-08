using System.Globalization;

namespace TilesetMonk.App;

internal sealed partial class MonkApp
{
    private static readonly string[] _helpLines =
    [
        "Pictures and projects",
        "  open <file>                 a project (.tmonk) or a picture to convert",
        "  convert                     convert the picture again",
        "  grid <columns> [rows|auto]  grid size (converts again, or resizes a drawing)",
        "  colors <n>                  palette size for conversion, 1-240 (converts again)",
        "  save [file.tmonk]           save the project (Ctrl+S)",
        "  export <file.svg|file.png> [style=square|gap|rounded] [scale=N] [gap=0.15] [grout=#101010]",
        "Tiles",
        "  tiles <folder|file.tiles> [pattern]   load a tileset (pattern default *.png)",
        "  savetiles <file.tiles>      save the tileset",
        "  edit [n]                    edit a tile (right-click a tile); Esc or 'done' to finish",
        "  newtile [name]              add an empty tile and edit it",
        "Brush and colors",
        "  tile <n>, fg <n>, bg <n>    choose the brush (or click the panel: left fg, right bg)",
        "  brush all|tile|colors       what painting changes",
        "  color <n> <#rrggbb>         change a palette color",
        "  outline on|off              a line inside the edge of every tile's shape",
        "  outline color <#rrggbb>     the color of the outline",
        "  outline width <n>           thickness as a part of a tile pixel, up to 0.5 (0.15 is thin)",
        "  undo, redo                  (Ctrl+Z, Ctrl+Y)",
        "  quit",
        "Mouse: left paints, right picks tile and colors, middle drag or wheel scrolls (Shift: sideways).",
        "Keys: Ctrl+arrows scroll, PageUp/PageDown, Up/Down for earlier commands, F1 toggles this help.",
    ];

    /// <returns>False when the app should end.</returns>
    private bool Execute(string line)
    {
        var words = CommandLine.Split(line);
        if (words.Count == 0)
        {
            return true;
        }

        try
        {
            return Run(words[0].ToLowerInvariant(), [.. words.Skip(1)]);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or InvalidOperationException or FormatException)
        {
            Say(ex.Message, error: true);
            return true;
        }
    }

    private bool Run(string command, string[] args)
    {
        var session = _session;
        switch (command)
        {
            case "quit" or "exit":
                return false;
            case "help" or "?":
                _showHelp = true;
                break;
            case "open":
                var file = Arg(args, 0, "open <file>");
                Say($"Opening {Path.GetFileName(file)}...");
                Draw();
                if (Path.GetExtension(file).Equals(".tmonk", StringComparison.OrdinalIgnoreCase))
                {
                    session.OpenProject(file);
                }
                else
                {
                    session.OpenPicture(file);
                }

                DocumentReplaced();
                Say($"{Path.GetFileName(file)}: {Describe()}");
                break;
            case "convert":
                session.Reconvert();
                DocumentReplaced();
                Say($"Converted: {Describe()}");
                break;
            case "grid":
                Grid(args);
                break;
            case "colors":
                session.PaletteSize = Number(Arg(args, 0, "colors <n>"), 1, Session.MaxColors);
                ConvertIfPicture($"Palette size {session.PaletteSize}");
                break;
            case "save":
                session.SaveProject(args.Length > 0 ? args[0] : null);
                Say($"Saved {session.ProjectPath}");
                break;
            case "export":
                Export(args);
                break;
            case "tiles":
                session.LoadTiles(Arg(args, 0, "tiles <folder|file.tiles> [pattern]"), args.Length > 1 ? args[1] : "*.png");
                DocumentReplaced();
                Say($"{session.Document.Tileset.Count} tiles loaded. {Describe()}");
                break;
            case "savetiles":
                ProjectFile.SaveTileset(session.Document.Tileset, Arg(args, 0, "savetiles <file.tiles>"));
                Say($"Saved {session.Document.Tileset.Count} tiles to {args[0]}");
                break;
            case "edit":
                _editingTile = args.Length > 0 ? Number(args[0], 0, session.Document.Tileset.Count - 1) : session.Brush.Tile;
                session.Brush = session.Brush with { Tile = _editingTile.Value };
                Say("Click pixels to set or clear them. Esc or 'done' when finished.");
                break;
            case "newtile":
                var index = session.AddTile(args.Length > 0 ? string.Join(' ', args) : $"tile{session.Document.Tileset.Count + 1}");
                _editingTile = index;
                session.Brush = session.Brush with { Tile = index };
                Say($"Tile {index} added. Click pixels to draw it.");
                break;
            case "done":
                _editingTile = null;
                Say("Tile editor closed.");
                break;
            case "tile":
                session.Brush = session.Brush with { Tile = Number(Arg(args, 0, "tile <n>"), 0, session.Document.Tileset.Count - 1) };
                break;
            case "fg":
                session.Brush = session.Brush with { Foreground = (byte)Number(Arg(args, 0, "fg <n>"), 0, session.Document.Palette.Count - 1) };
                break;
            case "bg":
                session.Brush = session.Brush with { Background = (byte)Number(Arg(args, 0, "bg <n>"), 0, session.Document.Palette.Count - 1) };
                break;
            case "brush":
                session.Brush = session.Brush with
                {
                    Mode = Arg(args, 0, "brush all|tile|colors").ToLowerInvariant() switch
                    {
                        "all" => BrushMode.All,
                        "tile" => BrushMode.Tile,
                        "colors" or "color" => BrushMode.Colors,
                        var other => throw new FormatException($"Unknown brush mode '{other}'; use all, tile or colors."),
                    },
                };
                break;
            case "color":
                var colorIndex = Number(Arg(args, 0, "color <n> <#rrggbb>"), 0, session.Document.Palette.Count - 1);
                if (!ColorMath.TryParseHex(Arg(args, 1, "color <n> <#rrggbb>"), out var rgb))
                {
                    throw new FormatException($"'{args[1]}' is not a #rrggbb color.");
                }

                session.SetColor(colorIndex, rgb);
                Say($"Color {colorIndex} set to {ColorMath.ToHex(rgb)}.");
                break;
            case "outline":
                Outline(args);
                break;
            case "undo":
                Say(session.Undo() ? "Undone." : "Nothing to undo.");
                AfterHistory();
                break;
            case "redo":
                Say(session.Redo() ? "Redone." : "Nothing to redo.");
                AfterHistory();
                break;
            default:
                Say($"Unknown command '{command}'. Type 'help'.", error: true);
                break;
        }

        return true;
    }

    private void Grid(string[] args)
    {
        const string usage = "grid <columns> [rows|auto]";
        var session = _session;
        var columns = Number(Arg(args, 0, usage), 1, TileDocument.MaxSize);
        int? rows = args.Length > 1 && !args[1].Equals("auto", StringComparison.OrdinalIgnoreCase)
            ? Number(args[1], 1, TileDocument.MaxSize)
            : null;
        session.Columns = columns;
        session.Rows = rows;
        if (session.SourceImage is null)
        {
            session.ResizeDocument(columns, rows ?? session.Document.Rows);
            DocumentReplaced();
            Say($"Drawing resized to {Describe()}");
            return;
        }

        ConvertIfPicture($"Grid {columns} x {rows?.ToString(CultureInfo.InvariantCulture) ?? "auto"}");
    }

    private void Outline(string[] args)
    {
        const string usage = "outline on|off, outline color <#rrggbb>, outline width <n>";
        var outline = _session.Document.Outline;
        outline = Arg(args, 0, usage).ToLowerInvariant() switch
        {
            "on" => outline with { Visible = true },
            "off" => outline with { Visible = false },
            "color" => outline with
            {
                Visible = true,
                Color = ColorMath.TryParseHex(Arg(args, 1, usage), out var color) ? color : throw new FormatException($"'{args[1]}' is not a #rrggbb color."),
            },
            "width" => outline with
            {
                Visible = true,
                Width = double.TryParse(Arg(args, 1, usage), NumberStyles.Float, CultureInfo.InvariantCulture, out var width) && width is > 0 and <= TileOutline.MaxWidth
                    ? width
                    : throw new FormatException($"'{args[1]}' should be a number more than 0 and at most {TileOutline.MaxWidth}."),
            },
            _ => throw new FormatException($"Usage: {usage}"),
        };
        _session.SetOutline(outline);
        Say(outline.Visible
            ? string.Create(CultureInfo.InvariantCulture, $"Outline on: {ColorMath.ToHex(outline.Color)}, width {outline.Width:0.##} of a tile pixel.")
            : "Outline off.");
    }

    private void Export(string[] args)
    {
        var path = Arg(args, 0, "export <file.svg|file.png> [style=...] [scale=N] [gap=F] [grout=#rrggbb]");
        var options = new ExportOptions();
        foreach (var setting in args.Skip(1))
        {
            var parts = setting.Split('=', 2);
            var value = parts.Length == 2 ? parts[1] : throw new FormatException($"'{setting}' should be name=value.");
            options = parts[0].ToLowerInvariant() switch
            {
                "style" => options with
                {
                    Style = Enum.TryParse<PixelStyle>(value, ignoreCase: true, out var style) && Enum.IsDefined(style)
                        ? style
                        : throw new FormatException($"Unknown style '{value}'; use square, gap or rounded."),
                },
                "scale" => options with { PixelSize = Number(value, 1, ExportOptions.MaxPixelSize) },
                "gap" => options with { Gap = Fraction(value) },
                "radius" => options with { CornerRadius = Fraction(value) },
                "grout" => options with
                {
                    GroutColor = ColorMath.TryParseHex(value, out var grout) ? grout : throw new FormatException($"'{value}' is not a #rrggbb color."),
                },
                _ => throw new FormatException($"Unknown export setting '{parts[0]}'."),
            };
        }

        var extension = Path.GetExtension(path).ToLowerInvariant();
        switch (extension)
        {
            case ".svg":
                SvgExporter.Save(_session.Document, path, options);
                break;
            case ".png":
                PngExporter.Save(_session.Document, path, options);
                break;
            default:
                throw new FormatException("Export to a .svg or .png file.");
        }

        Say($"Exported {Path.GetFullPath(path)}");
    }

    private void ConvertIfPicture(string what)
    {
        if (_session.SourceImage is null)
        {
            Say($"{what}. The setting is used for the next picture opened.");
            return;
        }

        Say($"{what}: converting...");
        Draw();
        _session.Reconvert();
        DocumentReplaced();
        Say($"{what}: {Describe()}");
    }

    private void DocumentReplaced()
    {
        if (_editingTile >= _session.Document.Tileset.Count)
        {
            _editingTile = null;
        }

        ClampView();
    }

    private void AfterHistory()
    {
        DocumentReplaced();
        ClampView();
    }

    private string Describe()
    {
        var document = _session.Document;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{document.Columns} x {document.Rows} cells, {document.Tileset.Count} tiles, {document.Palette.Count} colors");
    }

    private static string Arg(string[] args, int index, string usage) =>
        index < args.Length ? args[index] : throw new FormatException($"Usage: {usage}");

    private static int Number(string text, int min, int max) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= min && value <= max
            ? value
            : throw new FormatException($"'{text}' should be a number from {min} to {max}.");

    private static double Fraction(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value is >= 0 and <= 0.5
            ? value
            : throw new FormatException($"'{text}' should be a number from 0 to 0.5.");
}
