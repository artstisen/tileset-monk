using System.Globalization;

namespace TilesetMonk.App;

public sealed partial class MonkApp
{
    /// <returns>False when the app should end.</returns>
    private bool Execute(string line)
    {
        var command = ParsedCommand.Parse(line);
        if (command.Name.Length == 0)
        {
            return true;
        }

        // A command in the middle of a stroke ends it: after an undo, the rest of the stroke would be drawn without an undo step.
        EndStroke();

        // The drawing shows the color being chosen, so it is used before the drawing is written or converted.
        if (command.Name is "save" or "export" or "out" or "process" or "render" or "convert" && _colorEditor is { } editor && editor.Current != editor.Original)
        {
            UseEditedColor(editor);
        }

        try
        {
            var keepRunning = Run(command);
            if (_confirm is { } question)
            {
                // Done only after a yes, and remembered then.
                _confirm = question with
                {
                    OnYes = () =>
                    {
                        question.OnYes();
                        RememberAction(command, line);
                    },
                };
                return keepRunning;
            }

            RememberAction(command, line);
            return keepRunning;
        }
        catch (Exception ex) when (IsCommandFailure(ex))
        {
            Say(ex.Message, error: true);
            return true;
        }
    }

    // Runs what a yes to a question does, with the same handling of failures as a typed command.
    private void RunSafely(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (IsCommandFailure(ex))
        {
            Say(ex.Message, error: true);
        }
    }

    // The failures a command can expect (a file that cannot be read, a value out of range), shown as a message.
    private static bool IsCommandFailure(Exception ex) =>
        ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or FormatException;

    private bool Run(ParsedCommand parsed)
    {
        var session = _session;
        var command = parsed.Name;
        string[] args = [.. parsed.Arguments];
        switch (command)
        {
            case "quit" or "exit":
                Leave();
                return !_leaving;
            case "help" or "?":
                _showHelp = true;
                _helpTop = 0;
                break;
            case "open":
                var file = PathArgument(parsed, 0, null, "open <file>");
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
                Say(session.IsPictureIncomplete
                    ? $"{Path.GetFileName(file)} is incomplete: a part of the picture is missing. {Describe()}"
                    : $"{Path.GetFileName(file)}: {Describe()}");
                break;
            case "clear":
                ClearAll();
                break;
            case "tab":
                SwitchTab(Arg(args, 0, "tab pre|tiles|pixel|out").ToLowerInvariant() switch
                {
                    "pre" => PanelTab.Pre,
                    "tiles" => PanelTab.Tiles,
                    "pixel" => PanelTab.Pixel,
                    "out" => PanelTab.Out,
                    _ => throw new FormatException("Usage: tab pre|tiles|pixel|out."),
                });
                break;
            case "pixels":
                PixelsCommand(args);
                break;
            case "metadata":
                MetadataCommand(parsed);
                break;
            case "out":
                OutCommand(parsed);
                break;
            case "stamp":
                LoadStamp(PathArgument(parsed, 0, null, "stamp <picture>"));
                break;
            case "pre":
                PreCommand(args);
                break;
            case "process":
                AskProcess();
                break;
            case "generate":
                Generate(args);
                break;
            case "convert" or "render":
                session.Reconvert();
                DocumentReplaced();
                Say($"Converted: {Describe()}");
                break;
            case "grid":
                Grid(args);
                break;
            case "colors" when args.Length > 0 && args[0].Equals("from", StringComparison.OrdinalIgnoreCase):
                var from = PathArgument(parsed, 1, null, "colors from <picture|project.tmonk>");
                Say($"Taking the colors of {Path.GetFileName(from)}...");
                Draw();
                var taken = session.UsePaletteFrom(from);
                DocumentReplaced();
                Say($"{taken} colors taken from {Path.GetFileName(from)} and kept; the tiles are as they were. Ctrl+Z undoes it.");
                break;
            case "colors":
                var size = Number(Arg(args, 0, "colors <n>|from <picture>"), 1, Session.MaxColors);
                if (session.SourceImage is null)
                {
                    session.ConvertToColors(size);
                    Say($"Palette size {size}. The setting is used for the next picture opened.");
                    break;
                }

                ConvertAgain($"Palette size {size}", () => session.ConvertToColors(size));
                break;
            case "adjust" when args.Length == 1 && args[0].Equals("reset", StringComparison.OrdinalIgnoreCase):
                Say(_adjuster.Reset(session) ? "Palette back to the original colors." : "The palette is not adjusted.");
                break;
            case "saturation" or "hue" or "lightness" or "brightness" or "contrast":
                AdjustPalette(command, args);
                break;
            case "save":
                if (parsed.Count == 0)
                {
                    session.SaveProject(null);
                    Say($"Saved {session.ProjectPath}");
                    break;
                }

                var project = WithExtension(PathArgument(parsed, 0, null, "save [file.tmonk]"), ".tmonk");
                WriteFile(project, () =>
                {
                    session.SaveProject(project);
                    Say($"Saved {project}");
                }, _pathComparer.Equals(project, session.ProjectPath));
                break;
            case "export":
                Export(parsed);
                break;
            case "tiles" when args.Length == 1 && args[0].Equals("reset", StringComparison.OrdinalIgnoreCase):
                AddTileset(BuiltInTiles.Create(), "Built-in tiles");
                break;
            case "tiles" when args.Length == 1 && args[0].Equals("letters", StringComparison.OrdinalIgnoreCase):
                AddTileset(BuiltInTiles.Letters(), "Letters and digits");
                break;
            case "tiles":
                // A last word with * or ? is the pattern; everything before it is the folder or file, spaces included.
                var hasPattern = parsed.Count > 1 && args[^1].AsSpan().IndexOfAny('*', '?') >= 0;
                var loaded = Session.ReadTiles(
                    PathArgument(parsed, 0, hasPattern ? parsed.Count - 1 : null, "tiles <folder|file.tiles> [pattern]"),
                    hasPattern ? args[^1] : "*.png");
                AddTileset(loaded, $"{loaded.Count} tiles");
                break;
            case "savetiles":
                var tilesFile = WithExtension(PathArgument(parsed, 0, null, "savetiles <file.tiles>"), ".tiles");
                WriteFile(tilesFile, () =>
                {
                    ProjectFile.SaveTileset(session.Tiles, tilesFile);
                    _tilesFiles[tilesFile] = session.Library.CurrentId;
                    Say($"Saved {session.Tiles.Count} tiles to {tilesFile}");
                }, _tilesFiles.TryGetValue(tilesFile, out var written) && written == session.Library.CurrentId);
                break;
            case "edit":
                var edited = args.Length > 0 ? Number(args[0], 0, session.Tiles.Count - 1) : session.Brush.Tile;
                EditTile(edited);
                session.Brush = session.Brush with { Tile = edited };
                Say("Click pixels to set or clear them. Done or Esc when finished.");
                break;
            case "newtile":
                var index = session.AddTile(args.Length > 0 ? string.Join(' ', args) : $"tile{session.Tiles.Count + 1}");
                EditTile(index);
                session.Brush = session.Brush with { Tile = index };
                Say($"Tile {index} added. Click pixels to draw it.");
                break;
            case "tileset":
                TilesetCommand(args);
                break;
            case "palette":
                PaletteCommand(args);
                break;
            case "done":
                Say(_editingTile is null ? "No tile is being edited." : "Tile editor closed.");
                _editingTile = null;
                break;
            case "tile":
                TileCommand(args);
                break;
            case "fg":
                session.Brush = session.Brush with { Foreground = (byte)Number(Arg(args, 0, "fg <n>"), 0, session.Colors.Count - 1) };
                break;
            case "bg":
                session.Brush = session.Brush with { Background = (byte)Number(Arg(args, 0, "bg <n>"), 0, session.Colors.Count - 1) };
                break;
            case "brush":
                session.Brush = session.Brush with
                {
                    Mode = Arg(args, 0, "brush all|tile|colors|erase").ToLowerInvariant() switch
                    {
                        "all" => BrushMode.All,
                        "tile" => BrushMode.Tile,
                        "colors" or "color" => BrushMode.Colors,
                        "erase" => BrushMode.Erase,
                        var other => throw new FormatException($"Unknown brush mode '{other}'; use all, tile, colors or erase."),
                    },
                };
                Say(session.Brush.Mode == BrushMode.Erase
                    ? "Brush erase: painting makes cells blank in the canvas color."
                    : $"Brush {session.Brush.Mode.ToString().ToLowerInvariant()}.");
                break;
            case "color":
                var colorIndex = Number(Arg(args, 0, "color <n> [#rrggbb]"), 0, session.Colors.Count - 1);
                if (args.Length == 1)
                {
                    OpenColorEditor(ColorEditorTarget.PaletteColor, colorIndex);
                    break;
                }

                var rgb = HexArgument(Arg(args, 1, "color <n> <#rrggbb>"));
                session.SetColor(colorIndex, rgb);
                Say($"Color {colorIndex} set to {ColorMath.ToHex(rgb)}.");
                break;
            case "empty":
                RecolorEmpty(args);
                break;
            case "fill":
                FillBlanks(args);
                break;
            case "canvas":
                if (args.Length == 0)
                {
                    OpenColorEditor(ColorEditorTarget.Canvas);
                    break;
                }

                SetCanvasColor(ColorArgument(args[0]));
                break;
            case "swap":
                // Only the brush changes; the palette colors stay where they are.
                session.Brush = session.Brush with { Foreground = session.Brush.Background, Background = session.Brush.Foreground };
                Say(string.Create(CultureInfo.InvariantCulture, $"Brush colors swapped: fg {session.Brush.Foreground}, bg {session.Brush.Background}."));
                break;
            case "random":
                _session.RandomTiles = IsOn(args, 0, "random on|off");
                Say(_session.RandomTiles
                    ? "Random tiles on: painting puts a random tile in each cell, never an empty one."
                    : "Random tiles off: painting uses the brush tile.");
                break;
            case "use":
                UseTiles(Arg(args, 0, "use <n>|all"));
                break;
            case "outline":
                Outline(args);
                break;
            case "zoom":
                ZoomDrawing(Arg(args, 0, "zoom in|out|reset|fit|<n>"));
                break;
            case "ui":
                UiSize(args);
                break;
            case "undo":
                StepThroughUndo(() => Say(session.Undo() ? "Undone." : "Nothing to undo."));
                break;
            case "redo":
                StepThroughUndo(() => Say(session.Redo() ? "Redone." : "Nothing to redo."));
                break;
            default:
                Say($"Unknown command '{command}'. Type 'help'.", error: true);
                break;
        }

        return true;
    }

    private void StepThroughUndo(Action step)
    {
        var edited = _editingTile is { } tile ? _session.Tiles[tile].Name : null;
        step();

        // A tile added or moved can be another one at the same place now.
        if (_editingTile is { } index && (index >= _session.Tiles.Count || _session.Tiles[index].Name != edited))
        {
            EndTileEditing();
        }

        DocumentReplaced();
    }

    private void Grid(string[] args)
    {
        const string usage = "grid <columns> [rows|auto]";
        var session = _session;
        var columns = Number(Arg(args, 0, usage), 1, TileDocument.MaxSize);
        int? rows = args.Length > 1 && !args[1].Equals("auto", StringComparison.OrdinalIgnoreCase)
            ? Number(args[1], 1, TileDocument.MaxSize)
            : null;
        if (!session.CanConvert)
        {
            session.ConvertToGrid(columns, rows);
            DocumentReplaced();
            Say($"Drawing resized to {Describe()}");
            return;
        }

        ConvertAgain($"Grid {columns} x {rows?.ToString(CultureInfo.InvariantCulture) ?? "auto"}", () => session.ConvertToGrid(columns, rows));
    }

    private void TileCommand(string[] args)
    {
        const string usage = "tile <n>, tile move <n> <to>, tile delete|duplicate|invert|clear <n>, tile flip <n> h|v";
        var session = _session;
        var last = session.Tiles.Count - 1;
        switch (Arg(args, 0, usage).ToLowerInvariant())
        {
            case "move":
                var from = Number(Arg(args, 1, usage), 0, last);
                var to = Number(Arg(args, 2, usage), 0, last);
                session.MoveTile(from, to);
                EndTileEditing();
                Say(string.Create(CultureInfo.InvariantCulture, $"Tile {from} moved to {to}. The drawing does not change."));
                break;
            case "delete":
                var index = Number(Arg(args, 1, usage), 0, last);
                var name = session.Tiles[index].Name;
                session.DeleteTile(index);
                EndTileEditing();
                Say($"Tile {index} ('{name}') deleted; the drawing keeps any copy of it. Ctrl+Z brings it back.");
                break;
            case "duplicate":
                var copied = session.DuplicateTile(Number(Arg(args, 1, usage), 0, last));
                EndTileEditing();
                Say(string.Create(CultureInfo.InvariantCulture, $"Tile {copied - 1} copied to {copied}. Change the copy and the original stays as it was."));
                break;
            case "flip":
                var flipped = Number(Arg(args, 1, usage), 0, last);
                var horizontal = Arg(args, 2, usage).ToLowerInvariant() switch
                {
                    "h" => true,
                    "v" => false,
                    var other => throw new FormatException($"Unknown direction '{other}'; use h (left to right) or v (top to bottom)."),
                };
                ChangeTileMask(flipped, mask => horizontal ? mask.FlipHorizontal() : mask.FlipVertical(), horizontal ? "flipped left to right" : "flipped top to bottom");
                break;
            case "invert":
                ChangeTileMask(Number(Arg(args, 1, usage), 0, last), mask => mask.Invert(), "inverted");
                break;
            case "clear":
                ChangeTileMask(Number(Arg(args, 1, usage), 0, last), mask => mask.Cleared(), "cleared");
                break;
            case var number:
                session.Brush = session.Brush with { Tile = Number(number, 0, last) };
                break;
        }
    }

    // Flip, invert and clear change a tile as the tile editor does: cells painted with it change too.
    private void ChangeTileMask(int index, Func<TileMask, TileMask> change, string done)
    {
        var tile = _session.Tiles[index];
        _session.SetTile(index, tile with { Mask = change(tile.Mask) });
        Say(string.Create(CultureInfo.InvariantCulture, $"Tile {index} {done}; cells painted with it changed too. Ctrl+Z undoes it."));
    }

    private void TilesetCommand(string[] args)
    {
        const string usage = "tileset next|prev|<n>|add|delete|manage|done";
        var session = _session;
        var what = Arg(args, 0, usage).ToLowerInvariant();
        switch (what)
        {
            case "manage":
                OpenManager();
                return;
            case "done":
                CloseManager();
                return;
            case "next" or ">":
                session.StepTileset(1);
                break;
            case "prev" or "previous" or "<":
                session.StepTileset(-1);
                break;
            case "add" or "+":
                session.CopyTileset();
                Say(string.Create(CultureInfo.InvariantCulture, $"Tileset {session.Library.Count} added, a copy of the one shown. Change its tiles and the original stays as it was."));
                return;
            case "delete":
                session.DeleteTileset();
                Say(string.Create(CultureInfo.InvariantCulture, $"Tileset deleted; {session.Library.Count} left. The drawing keeps any tiles it uses. Ctrl+Z brings it back."));
                EndTileEditing();
                return;
            default:
                session.SelectTileset(Number(what, 1, session.Library.Count) - 1);
                break;
        }

        EndTileEditing();
        Say(string.Create(CultureInfo.InvariantCulture, $"Tileset {session.Library.Selected + 1} of {session.Library.Count}: {session.Tiles.Count} tiles."));
    }

    private void PaletteCommand(string[] args)
    {
        const string usage = "palette next|prev|<n>|add|delete";
        var session = _session;
        var what = Arg(args, 0, usage).ToLowerInvariant();
        switch (what)
        {
            case "next" or ">":
                session.StepPalette(1);
                break;
            case "prev" or "previous" or "<":
                session.StepPalette(-1);
                break;
            case "add" or "+":
                session.CopyPalette();
                Say(string.Create(CultureInfo.InvariantCulture, $"Palette {session.Palettes.Count} added, a copy of the one shown. Change its colors and the original stays as it was."));
                return;
            case "delete":
                session.DeletePalette();
                Say(string.Create(CultureInfo.InvariantCulture, $"Palette deleted; {session.Palettes.Count} left. The drawing keeps the colors it uses. Ctrl+Z brings it back."));
                _colorEditor = null;
                return;
            default:
                session.SelectPalette(Number(what, 1, session.Palettes.Count) - 1);
                break;
        }

        // The color editor edits a color of the palette in the panel, so it closes when another palette is shown.
        _colorEditor = null;
        var kind = session.Palettes.PictureSelected ? "the picture palette" : "a saved palette";
        Say(string.Create(CultureInfo.InvariantCulture, $"Palette {session.Palettes.Selected + 1} of {session.Palettes.Count}, {kind}: {session.Colors.Count} colors."));
    }

    // The tile editor shows a tile of the tileset in the panel, so it closes when another tileset is shown.
    private void EndTileEditing() => _editingTile = null;

    private static string NextBrushMode(BrushMode mode) => mode switch
    {
        BrushMode.All => "tile",
        BrushMode.Tile => "colors",
        BrushMode.Colors => "erase",
        _ => "all",
    };

    // The tile editor takes the view, so a color editor open over it closes (it would take clicks and keys unseen).
    private void EditTile(int tile)
    {
        _editingTile = tile;
        _editorTileset = _session.Library.CurrentId;
        _colorEditor = null;
    }

    private void RecolorEmpty(string[] args)
    {
        const string usage = "empty <color> [<old color>], each a palette number or #rrggbb";
        var color = ColorArgument(Arg(args, 0, usage));
        uint? only = args.Length > 1 ? ColorArgument(args[1]) : null;
        var changed = _session.RecolorEmpty(color, only);
        Say(changed == 0
            ? "No empty cells to change."
            : string.Create(CultureInfo.InvariantCulture, $"{changed} empty cells set to {ColorMath.ToHex(color)}."));
    }

    private void SayShadeOffset() =>
        Say(string.Create(CultureInfo.InvariantCulture, $"Fill blanks offset {_session.ShadeOffset:0.0} (0.1 to 10): how much the tiles in filled cells stand out. Shift+click steps by 1."));

    private void FillBlanks(string[] args)
    {
        const string usage = "fill, fill auto on|off, or fill offset <0.1-10>";
        if (args.Length > 0 && args[0].Equals("offset", StringComparison.OrdinalIgnoreCase))
        {
            if (!ParsedCommand.TryParseDecimal(Arg(args, 1, usage), out var offset) || offset is < ColorMath.MinShadeOffset or > ColorMath.MaxShadeOffset)
            {
                throw new FormatException($"Usage: {usage}.");
            }

            _session.SetShadeOffset(offset);
            SayShadeOffset();
            return;
        }

        if (args.Length > 0)
        {
            _session.AutoFillBlanks = (args[0].ToLowerInvariant(), Arg(args, 1, usage).ToLowerInvariant()) switch
            {
                ("auto", "on") => true,
                ("auto", "off") => false,
                _ => throw new FormatException($"Usage: {usage}."),
            };
            Say(_session.AutoFillBlanks
                ? "Empty cells are filled each time a picture is opened or converted. Fill blanks fills those there are."
                : "Empty cells stay empty when a picture is opened or converted (Render converts this one again).");
            return;
        }

        var filled = _session.FillBlanks();
        Say(filled == 0
            ? "No empty cells to fill."
            : string.Create(CultureInfo.InvariantCulture, $"{filled} empty cells filled with random tiles. Ctrl+Z undoes it."));
    }

    // A color typed as a palette number (3) or as #rrggbb.
    private uint ColorArgument(string text)
    {
        if (ColorMath.TryParseHex(text, out var rgb) && (text.StartsWith('#') || text.Length == 6))
        {
            return rgb;
        }

        var palette = _session.Colors;
        return palette[Number(text, 0, palette.Count - 1)];
    }

    private void AdjustPalette(string what, string[] args)
    {
        var usage = $"{what} <change>, such as {what} -20";
        if (!ParsedCommand.TryParseDecimal(Arg(args, 0, usage), out var amount) || Math.Abs(amount) > 360)
        {
            throw new FormatException($"Usage: {usage}.");
        }

        // Typed changes add to the same totals as the panel's buttons, so the panel shows them and Reset undoes them too.
        var kind = what switch
        {
            "saturation" => AdjustKind.Saturation,
            "hue" => AdjustKind.Hue,
            "brightness" => AdjustKind.Brightness,
            "contrast" => AdjustKind.Contrast,
            _ => AdjustKind.Lightness,
        };
        _adjuster.Add(_session, kind, amount);
        Say($"Palette {what} now {_adjuster.Describe(kind)} against the original ({_adjuster.Summary()}). 'adjust reset' goes back.");
    }

    private void Outline(string[] args)
    {
        const string usage = "outline on|off, outline color [#rrggbb], outline width <n>";
        if (args is [var only] && only.Equals("color", StringComparison.OrdinalIgnoreCase))
        {
            OpenColorEditor(ColorEditorTarget.Outline);
            return;
        }

        var outline = _session.Document.Outline;
        outline = Arg(args, 0, usage).ToLowerInvariant() switch
        {
            "on" => outline with { Visible = true },
            "off" => outline with { Visible = false },
            "color" => outline with
            {
                Visible = true,
                Color = HexArgument(Arg(args, 1, usage)),
            },
            "width" => outline with
            {
                Visible = true,
                Width = ParsedCommand.TryParseDecimal(Arg(args, 1, usage), out var width) && width is > 0 and <= TileOutline.MaxWidth
                    ? width
                    : throw new FormatException($"'{args[1]}' should be a number more than 0 and at most 0.5, such as 0.15."),
            },
            _ => throw new FormatException($"Usage: {usage}."),
        };
        _session.SetOutline(outline);
        Say(outline.Visible
            ? string.Create(CultureInfo.InvariantCulture, $"Outline on: {ColorMath.ToHex(outline.Color)}, width {outline.Width:0.##} of a tile pixel.")
            : "Outline off.");
    }

    private void ConvertAgain(string what, Action convert)
    {
        Say($"{what}: converting...");
        Draw();
        convert();
        DocumentReplaced();
        Say($"{what}: {Describe()}");
    }

    // The Clear button: starts again as at start, asking first when there are unsaved changes it would lose (the typed clear does not).
    private void AskClear()
    {
        if (!_session.HasUnsavedChanges)
        {
            RunSafely(ClearAll);
            return;
        }

        Ask("Clear everything and start with an empty drawing? Any unsaved changes are lost (Ctrl+Z brings them back). y/n", ClearAll, "Not cleared.");
    }

    // Starts again as when the program starts: an empty drawing, the editors, manager and help closed, the Tiles tab, the zoom at
    // its default and the Pre tab's generate settings back at the start values. The saved tilesets and palettes stay.
    private void ClearAll()
    {
        _session.Clear();
        _managerOpen = false;
        EndManagerDrag();
        _editingTile = null;
        _showHelp = false;
        _tileTop = 0;
        _shownBrushTile = -1;
        _generateCount = 16;
        _generateVariety = 2;
        _pixelTool = PixelTool.Pencil;
        _centerLines = true;
        _drawing = new DrawingView(DefaultZoom());
        _zoomChosen = false;
        DocumentReplaced();
        SwitchTab(PanelTab.Tiles);
        Say("Cleared: an empty drawing, as at start. Ctrl+Z brings the earlier one back.");
    }

    private void DocumentReplaced()
    {
        // A size chosen with - and + and the colors in an open editor belonged to the document before.
        _gridColumns = null;
        _colorEditor = null;

        if (_editingTile >= _session.Tiles.Count)
        {
            _editingTile = null;
        }

        ClampDrawing();
    }

    private string Describe()
    {
        // The tile count is of the tileset shown, which converting uses; the drawing can hold other tiles too (blank, other sets).
        var document = _session.Document;
        var used = _session.UsedTiles;
        var shown = _session.Tiles.Count;
        return used < shown
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"{document.Columns} x {document.Rows} cells, {document.Tileset.Count} tiles (the first {used} of the {shown} shown were used), {_session.DocumentColorCount} colors")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"{document.Columns} x {document.Rows} cells, {document.Tileset.Count} tiles, {_session.DocumentColorCount} colors");
    }

    private static string PathArgument(ParsedCommand parsed, int from, int? to, string usage)
    {
        var text = parsed.Text(from, to);
        return string.IsNullOrWhiteSpace(text) ? throw new FormatException($"Usage: {usage}.") : ParsedCommand.ExpandPath(text);
    }

    // Adds a tileset and converts the picture with it, asking first when that would lose unsaved changes; no only adds it.
    private void AddTileset(Tileset tileset, string what)
    {
        void Add(bool convert)
        {
            var converted = _session.UseTileset(tileset, convert);
            DocumentReplaced();
            var added = $"{what} added as tileset {_session.Library.Count}.";
            Say(converted || _session.SourceImage is null ? $"{added} {Describe()}"
                : convert ? $"{added} The picture {Path.GetFileName(_session.SourceImage)} cannot be read, so the drawing is not converted."
                : $"{added} Render converts the picture with it.");
        }

        if (!_session.CanConvert || (!_session.HasUnsavedEdits && !_session.HasUnsavedPixels))
        {
            Add(convert: true);
            return;
        }

        Ask(
            "Convert the picture with these tiles? Any unsaved changes are lost; n only adds the tiles. y/n",
            () => Add(convert: true),
            () => Add(convert: false),
            enterIsYes: false);
    }

    private void UseTiles(string count)
    {
        _session.SetTileCount(count.Equals("all", StringComparison.OrdinalIgnoreCase) ? null : Number(count, 1, Tileset.MaxTiles));
        var used = _session.UsedTiles;
        var all = _session.Tiles.Count;
        Say(used == all
            ? $"All {all} tiles are used. Render converts with them."
            : $"The first {used} of {all} tiles are used for converting and Random. Render converts with them.");
    }

    private string NextTileCount() =>
        TileCountSteps.Next(_session.UsedTiles, _session.Tiles.Count) is { } next ? next.ToString(CultureInfo.InvariantCulture) : "all";

    private static string Arg(string[] args, int index, string usage) =>
        index < args.Length ? args[index] : throw new FormatException($"Usage: {usage}.");

    private static bool IsOn(string[] args, int index, string usage) => Arg(args, index, usage).ToLowerInvariant() switch
    {
        "on" => true,
        "off" => false,
        _ => throw new FormatException($"Usage: {usage}."),
    };

    private static uint HexArgument(string text) =>
        ColorMath.TryParseHex(text, out var color) ? color : throw new FormatException($"'{text}' is not a #rrggbb color.");

    private static int Number(string text, int min, int max) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= min && value <= max
            ? value
            : throw new FormatException($"'{text}' should be a number from {min} to {max}.");
}
