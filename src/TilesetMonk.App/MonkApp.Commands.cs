using System.Globalization;

namespace TilesetMonk.App;

internal sealed partial class MonkApp
{
    // The version of the program, as set in Directory.Build.props: major.minor.patch. Before the help, which uses it.
    private static readonly string _version = typeof(MonkApp).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    // The texts written into exported files.
    private ExportMetadata _metadata = new() { Software = $"Tileset Monk {_version}" };

    private static readonly string[] _helpLines =
    [
        $"Tileset Monk v{_version} by Lars Brandt Stisen (c) 2026",
        "",
        "Pictures and projects",
        "  open <file>                 a project (.tmonk) or a picture to convert",
        "  clear                       start again with an empty drawing, as at start (also Clear below the",
        "                              view, which asks y/n first when unsaved changes would be lost)",
        "  convert, render             convert the picture again, with the tileset shown (also Render under the",
        "                              tiles, which asks y/n first when unsaved changes would be lost)",
        "  grid <columns> [rows|auto]  grid size (converts again, or resizes a drawing); or Grid in the panel:",
        "                              - and + choose a size (Shift: half or double); Resample asks y/n when",
        "                              unsaved changes would be lost",
        "  colors <n>                  palette size for conversion, 1-240 (converts again)",
        "  colors from <file>          take the palette of another picture or project as the picture palette, and",
        "                              keep it for this picture; tiles stay, cells of that palette get the nearest new colors",
        "  saturation|hue|lightness <change>   change the whole palette: % saturation, degrees of hue,",
        "                              points of lightness (saturation -20, hue 10, lightness 5);",
        "                              or click Sat, Hue or Light in the panel, then - and +",
        "  brightness|contrast <change>  % brightness (middle tones lighter or darker, black and white kept)",
        "                              or contrast (lightness spread from the palette's average); or Bright",
        "                              and Contrast in the panel",
        "  adjust reset                back to the colors before all those changes (or Reset in the panel)",
        "  save [file.tmonk]           save the project (Ctrl+S)",
        "  export <file.svg|file.png> [style=square|gap|rounded] [scale=N] [gap=0.15] [grout=#101010]",
        "                              size=1280x640 makes the picture that size, with the drawing as large as fits in",
        "                              the middle; edge=#101010 is the color around it. With scale=8 too, the picture is a",
        "                              frame that crops the drawing: in the middle, or at=12,30 (its corner in tile pixels)",
        "  metadata title|author|copyright <text>  texts written into exported files, with the program's name; metadata",
        "                              shows them, metadata clear removes them",
        "Preprocess (the Pre tab)",
        "  tab pre|tiles|pixel|out     show a tab of the panel (or click it); Pre shows the samples the tiles are fitted to",
        "  pre dark|mid|bright <n>     lighten (up to 100) or darken (down to -100) the dark, middle or bright tones",
        "  pre contrast <n>            spread the lightness from the picture's average (up to 100) or draw it in (-100)",
        "  pre saturation <n>          more (up to 100, double) or less (down to -100, gray) saturated colors",
        "  pre sharpen <n>             sharpen the contours, 0-100",
        "  pre invert on|off           a negative of the picture (or Invert in the Pre tab)",
        "  pre color|gray|bw           keep the colors, make the picture gray, or black and white (split at the",
        "                              middle lightness; Mid moves the split); or the button by Invert",
        "  pre change <#from> <#to> [range]   change a color of the picture and colors near it (range 1-100);",
        "                              or click the view in the Pre tab and choose the new color",
        "  pre change delete <n>       remove a color change (or its x)",
        "  pre range <n>               how far around its color the selected change reaches, 1-100",
        "  pre reset                   back to no changes, color changes too (or Reset in the Pre tab)",
        "  process                     convert the picture again with these settings (or Process); asks y/n first",
        "                              when unsaved changes would be lost",
        "  generate [tiles [variety]]  add a tileset made for the picture (or Generate in the Pre tab): up to 4-64",
        "                              tiles, every two at least 1-6 pixels apart; Process converts with it",
        "Tiles",
        "  tiles <folder|file.tiles> [pattern]   add a tileset from a file or tile pictures (*.png)",
        "  tiles reset                 add the built-in tiles as a tileset",
        "  tiles letters               add the letters A-Z and digits 0-9 (and an empty tile) as a tileset",
        "  tileset next|prev|<n>       show another tileset to paint with (also < and > in the panel)",
        "  tileset add                 add a copy of the tileset shown, to change (also + in the panel)",
        "  tileset delete              delete the tileset shown; the drawing keeps the tiles it uses",
        "  tileset manage              open the tileset manager (also Manage in the panel): select, move, delete,",
        "                              add and edit tiles, and add copies of tiles from another tileset or the",
        "                              built-in tiles; Esc or Done closes it",
        "  tile move <n> <to>          move a tile of the tileset shown to another place",
        "  tile delete <n>             delete a tile of the tileset shown; the drawing keeps any copy of it",
        "  tile duplicate <n>          put a copy of a tile right after it",
        "  tile flip <n> h|v           mirror a tile left to right (h) or top to bottom (v)",
        "  tile invert|clear <n>       swap a tile's set and clear pixels, or clear them all; as with the tile",
        "                              editor, cells painted with the tile change too",
        "  use <n>|all                 convert and paint Random with the first n tiles of the tileset shown, or all",
        "                              (also the use button under the tiles: 8, 16, 24 or all); saved with the project",
        "  The tilesets are saved in the data folder next to the program, and come back at the next start.",
        "  savetiles <file.tiles>      save the tileset shown",
        "  edit [n]                    edit a tile (right-click a tile); Done, Esc or 'done' to finish",
        "  newtile [name]              add an empty tile and edit it",
        "Palettes",
        "  palette next|prev|<n>       show another palette to paint with (also < and > under the palette)",
        "  palette add                 add a copy of the palette shown, to change (also + under the palette)",
        "  palette delete              delete the palette shown; the drawing keeps the colors it uses",
        "  Changing a palette's colors changes the cells painted from it, never those of other palettes.",
        "  A converted picture or an opened project gives the picture palette, which converting replaces;",
        "  the other palettes are saved in the data folder.",
        "Brush and colors",
        "  tile <n>, fg <n>, bg <n>    choose the brush (or click the panel: left fg, right bg)",
        "  swap                        swap the brush's fg and bg colors (also / by the palette)",
        "  random on|off               paint random tiles (not empty ones) to fill an area; also Random in the panel",
        "  brush all|tile|colors|erase   what painting changes; erase makes cells blank, as Alt+left drag does",
        "                              (also click the mode by Brush in the panel)",
        "  color <n> [#rrggbb]         change a palette color; without a color, open the color editor",
        "                              (also Ctrl+click a color in the panel)",
        "  empty <color> [<old color>] give every empty cell (no tile shape shown) a color: a palette number",
        "                              or #rrggbb; with an old color, only the empty cells in that color",
        "  fill                        give every empty cell a random tile, a little lighter than its color (or",
        "                              darker on white), for texture on flat areas; also Fill blanks in the panel",
        "  fill auto on|off            do that each time a picture is opened or converted (on at start); also the",
        "                              box by Fill blanks",
        "  fill offset <0.1-10>        how much the tiles in filled cells stand out, also those filled before (3 at",
        "                              start); also Offset under Fill blanks (Shift+click steps by 1)",
        "  canvas [color]              the canvas color: the empty cells in the color most of them show; a",
        "                              palette number or #rrggbb; without one, open the color editor (also",
        "                              the color button under Canvas in the panel)",
        "  outline on|off              a line inside the edge of every tile's shape",
        "  outline color [#rrggbb]     the color of the outline; without a color, open the color editor",
        "                              (also the color button by Outline in the panel)",
        "  outline width <n>           thickness as a part of a tile pixel, up to 0.5 (0.15 is thin)",
        "Pixels (the Pixel tab): drawn over the tiles, which stay as they are; one for each tile pixel",
        "  pixels pencil|erase         the tool of the left button: draw, or show the tiles again",
        "  pixels fill|pick            fill up to the pixels drawn, or take a color from the drawing",
        "  pixels color <#rrggbb>      draw in a color the palette does not have",
        "  stamp <picture>             put a small picture on the drawing, pixel for pixel, its transparent parts left",
        "                              out (or Stamp): it follows the mouse; a click or Enter stamps, arrows move it, Esc ends",
        "  pixels show|hide|clear      show or hide the pixels, also in exports, or remove them all",
        "Output (the Out tab): a frame over the drawing that crops what is exported; the drawing stays as it is",
        "  out <file.png|file.svg>     export what is in the frame (or Export PNG and Export SVG in the tab)",
        "  out size <WxH>, out scale <n>  the size of the picture, and its pixels for each tile pixel",
        "  out at <x,y>, out center    move the frame: its corner in tile pixels, or to the middle (or drag it; arrows",
        "                              move it one pixel, Shift+arrows ten)",
        "  out style square|gap|rounded, out edge <#rrggbb>|auto  how pixels are drawn; the color past the drawing",
        "Other",
        "  undo, redo                  (Ctrl+Z, Ctrl+Y)",
        "  zoom in|out|reset|fit|<n>   zoom the drawing (Ctrl+wheel, Ctrl+plus, Ctrl+minus, Ctrl+0, or - + Fit",
        "                              under it): n screen pixels a tile pixel; the panel keeps its size",
        "  ui size in|out|reset|<size> the size of the whole screen's text (the font size, 6 to 72)",
        "  quit",
        "File names may contain spaces; ~ is the home folder. Quote a name to end it early: \"my file.png\".",
        "Mouse: left paints, Alt+left erases, right picks tile and colors;",
        "  middle drag, Ctrl+left drag or wheel scrolls (Shift: sideways). In the Pre tab, left picks a color to change.",
        "  In the Pixel tab, left uses the tool, Alt+left erases and right picks a color.",
        "  In the Out tab, left moves the frame.",
        "Keys: Ctrl+arrows scroll, PageUp/PageDown, Up/Down for earlier commands, F1 toggles this help.",
        "  Tab completes a file or folder name after open, save, export, colors from, tiles, savetiles, stamp, out;",
        "  Tab again goes through the matches when there are several.",
        "Buttons above the message line write a command to run with Enter or change first: Open, Save,",
        "  Export PNG, Export SVG and Colors from write the last one done, else one for the file open, else an",
        "  example; a click again writes an earlier one. Help opens this help.",
        "  In this help, the wheel, PageUp/PageDown and the arrow buttons at the right scroll it.",
        "  Close, Esc or a click closes it.",
    ];

    /// <returns>False when the app should end.</returns>
    private bool Execute(string line)
    {
        var command = ParsedCommand.Parse(line);
        if (command.Name.Length == 0)
        {
            return true;
        }

        try
        {
            var keepRunning = Run(command);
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
                return false;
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
                Say($"{Path.GetFileName(file)}: {Describe()}");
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
                session.PaletteSize = Number(Arg(args, 0, "colors <n>|from <picture>"), 1, Session.MaxColors);
                session.KeepPalette = false;
                session.SampledPalette = false;
                ConvertIfPicture($"Palette size {session.PaletteSize}");
                break;
            case "adjust" when args.Length == 1 && args[0].Equals("reset", StringComparison.OrdinalIgnoreCase):
                Say(_adjuster.Reset(session) ? "Palette back to the original colors." : "The palette is not adjusted.");
                break;
            case "saturation" or "hue" or "lightness" or "brightness" or "contrast":
                AdjustPalette(command, args);
                break;
            case "save":
                session.SaveProject(parsed.Count > 0 ? PathArgument(parsed, 0, null, "save [file.tmonk]") : null);
                Say($"Saved {session.ProjectPath}");
                break;
            case "export":
                Export(parsed);
                break;
            case "tiles" when args.Length == 1 && args[0].Equals("reset", StringComparison.OrdinalIgnoreCase):
                session.ResetTiles();
                DocumentReplaced();
                Say($"Built-in tiles added as tileset {session.Library.Count}. {Describe()}");
                break;
            case "tiles" when args.Length == 1 && args[0].Equals("letters", StringComparison.OrdinalIgnoreCase):
                session.AddLetters();
                DocumentReplaced();
                Say($"Letters and digits added as tileset {session.Library.Count}. {Describe()}");
                break;
            case "tiles":
                // A last word with * or ? is the pattern; everything before it is the folder or file, spaces included.
                var hasPattern = parsed.Count > 1 && args[^1].AsSpan().IndexOfAny('*', '?') >= 0;
                session.LoadTiles(
                    PathArgument(parsed, 0, hasPattern ? parsed.Count - 1 : null, "tiles <folder|file.tiles> [pattern]"),
                    hasPattern ? args[^1] : "*.png");
                DocumentReplaced();
                Say($"{session.Tiles.Count} tiles loaded as tileset {session.Library.Count}. {Describe()}");
                break;
            case "savetiles":
                var tilesFile = PathArgument(parsed, 0, null, "savetiles <file.tiles>");
                ProjectFile.SaveTileset(session.Tiles, tilesFile);
                Say($"Saved {session.Tiles.Count} tiles to {tilesFile}");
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
                _session.RandomTiles = Arg(args, 0, "random on|off").ToLowerInvariant() switch
                {
                    "on" => true,
                    "off" => false,
                    var other => throw new FormatException($"Unknown setting '{other}'; use random on or random off."),
                };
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
                Say(session.Undo() ? "Undone." : "Nothing to undo.");
                DocumentReplaced();
                break;
            case "redo":
                Say(session.Redo() ? "Redone." : "Nothing to redo.");
                DocumentReplaced();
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
            throw new FormatException($"Usage: {usage}");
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
            _ => throw new FormatException($"Usage: {usage}"),
        };
        _session.SetOutline(outline);
        Say(outline.Visible
            ? string.Create(CultureInfo.InvariantCulture, $"Outline on: {ColorMath.ToHex(outline.Color)}, width {outline.Width:0.##} of a tile pixel.")
            : "Outline off.");
    }

    private void Export(ParsedCommand parsed)
    {
        // The file name runs up to the first name=value setting, so it may contain spaces.
        var settingsFrom = parsed.FirstSetting(1);
        var path = PathArgument(parsed, 0, settingsFrom, "export <file.svg|file.png> [style=...] [scale=N] [size=WxH] [at=X,Y] [edge=#rrggbb] [gap=F] [grout=#rrggbb]");
        var options = new ExportOptions { Metadata = _metadata };
        var scaled = false;
        foreach (var setting in parsed.Arguments.Skip(settingsFrom))
        {
            var parts = setting.Split('=', 2);
            var value = parts.Length == 2 ? parts[1] : throw new FormatException($"'{setting}' should be name=value.");
            scaled |= parts[0].Equals("scale", StringComparison.OrdinalIgnoreCase);
            options = parts[0].ToLowerInvariant() switch
            {
                "style" => options with { Style = StyleArgument(value) },
                "scale" => options with { PixelSize = Number(value, 1, ExportOptions.MaxPixelSize) },
                "size" => options with { Size = SizeArgument(value) },
                "at" => options with { Corner = CornerArgument(value) },
                "edge" => options with { EdgeColor = HexArgument(value) },
                "gap" => options with { Gap = Fraction(value) },
                "radius" => options with { CornerRadius = Fraction(value) },
                "grout" => options with
                {
                    GroutColor = HexArgument(value),
                },
                _ => throw new FormatException($"Unknown export setting '{parts[0]}'."),
            };
        }

        if (options.Size is null && (options.EdgeColor ?? (object?)options.Corner) is not null)
        {
            throw new FormatException("at and edge need size=WxH, such as size=1280x640: the corner of that picture, and the color around the drawing.");
        }

        if (options.Corner is not null && !scaled)
        {
            throw new FormatException("at needs scale=N too: the output pixels for each tile pixel.");
        }

        // A size and a scale are a frame over the drawing: in the middle, unless at says where.
        if (options.Size is var (width, height) && scaled)
        {
            var pixels = _session.Document.Pixels;
            options = options with
            {
                Corner = options.Corner
                    ?? ((int)Math.Floor((pixels.Width - ((double)width / options.PixelSize)) / 2), (int)Math.Floor((pixels.Height - ((double)height / options.PixelSize)) / 2)),
            };
        }

        ExportTo(path, options);
    }

    private static PixelStyle StyleArgument(string text) =>
        Enum.TryParse<PixelStyle>(text, ignoreCase: true, out var style) && Enum.IsDefined(style)
            ? style
            : throw new FormatException($"Unknown style '{text}'; use square, gap or rounded.");

    private void ExportTo(string path, ExportOptions options)
    {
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

    // A corner typed as 12,30, in tile pixels.
    private static (int X, int Y) CornerArgument(string text)
    {
        var parts = text.Split(',');
        return parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var x)
            && int.TryParse(parts[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var y)
            && x is >= -ExportOptions.MaxCorner and <= ExportOptions.MaxCorner && y is >= -ExportOptions.MaxCorner and <= ExportOptions.MaxCorner
                ? (x, y)
                : throw new FormatException($"'{text}' is not a corner; use x,y in tile pixels, such as at=12,30.");
    }

    // The texts written into exported files; the program is always there.
    private void MetadataCommand(ParsedCommand parsed)
    {
        const string usage = "metadata, metadata title|author|copyright <text>, or metadata clear";
        if (parsed.Count > 0)
        {
            var what = parsed.Arguments[0].ToLowerInvariant();
            if (what == "clear" && parsed.Count == 1)
            {
                _metadata = new ExportMetadata { Software = _metadata.Software };
            }
            else
            {
                var text = parsed.Text(1).Trim();
                if (!ExportMetadata.IsValid(text))
                {
                    throw new FormatException($"Usage: {usage}. A text is one line of at most {ExportMetadata.MaxLength} characters.");
                }

                _metadata = what switch
                {
                    "title" => _metadata with { Title = text },
                    "author" => _metadata with { Author = text },
                    "copyright" => _metadata with { Copyright = text },
                    _ => throw new FormatException($"Usage: {usage}."),
                };
            }
        }

        Say($"In exported files: {_metadata.Software}; title: {_metadata.Title ?? "none"}; author: {_metadata.Author ?? "none"}; copyright: {_metadata.Copyright ?? "none"}.");
    }

    // A size typed as 1280x640.
    private static (int Width, int Height) SizeArgument(string text)
    {
        var parts = text.Split('x', 'X');
        return parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var width)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var height)
            && width is >= 1 and <= PngExporter.MaxDimension && height is >= 1 and <= PngExporter.MaxDimension
                ? (width, height)
                : throw new FormatException($"'{text}' is not a size; use width x height in pixels, such as size=1280x640 (at most {PngExporter.MaxDimension} each way).");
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

    // The Clear button: starts again as at start, asking first when there are unsaved changes it would lose (the typed clear does not).
    private void AskClear()
    {
        if (!_session.HasUnsavedEdits && !_session.HasUnsavedPixels)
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
        _managerDrag = null;
        _managerDropTarget = null;
        _editingTile = null;
        _hexInput = false;
        _showHelp = false;
        _tileTop = 0;
        _shownBrushTile = -1;
        _generateCount = 16;
        _generateVariety = 2;
        _pixelTool = PixelTool.Pencil;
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
        return string.IsNullOrWhiteSpace(text) ? throw new FormatException($"Usage: {usage}") : ParsedCommand.ExpandPath(text);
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
        index < args.Length ? args[index] : throw new FormatException($"Usage: {usage}");

    private static uint HexArgument(string text) =>
        ColorMath.TryParseHex(text, out var color) ? color : throw new FormatException($"'{text}' is not a #rrggbb color.");

    private static int Number(string text, int min, int max) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= min && value <= max
            ? value
            : throw new FormatException($"'{text}' should be a number from {min} to {max}.");

    private static double Fraction(string text) =>
        ParsedCommand.TryParseDecimal(text, out var value) && value is >= 0 and <= 0.5
            ? value
            : throw new FormatException($"'{text}' should be a number from 0 to 0.5.");
}
