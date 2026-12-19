using AsciiCanvas;

namespace TilesetMonk.App;

// The help (F1).
public sealed partial class MonkApp
{
    // The version of the program, as set in Directory.Build.props: major.minor.patch. Before the help, which uses it.
    private static readonly string _version = typeof(MonkApp).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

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
        "                              keep it for this picture; tiles stay, cells of that palette get the nearest colors",
        "  saturation|hue|lightness <change>   change the whole palette: % saturation, degrees of hue,",
        "                              points of lightness (saturation -20, hue 10, lightness 5);",
        "                              or click Sat, Hue or Light in the panel, then - and +",
        "  brightness|contrast <change>  % brightness (middle tones lighter or darker, black and white kept)",
        "                              or contrast (lightness spread from the palette's average); or Bright",
        "                              and Contrast in the panel",
        "  adjust reset                back to the colors before all those changes (or Reset in the panel)",
        "  save [file.tmonk]           save the project (Ctrl+S); saving and exporting ask y/n before they replace a file",
        "  export <file.svg|file.png> [style=square|gap|rounded] [scale=N] [gap=0.15] [grout=#101010]",
        "                              size=1280x640 makes the picture that size, with the drawing as large as fits in",
        "                              the middle; edge=#101010 is the color around it. With scale=8 too, the picture is a",
        "                              frame that crops the drawing: in the middle, or at=12,30 (its corner in tile pixels)",
        "  metadata title|author|copyright <text>  texts written into exported files, with the program's name; metadata",
        "                              shows them, without a text removes one, and metadata clear removes all (or click",
        "                              them in the Out tab). The title goes with the project, the others with the app",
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
        "                              out (or Stamp): it follows the mouse; click or Enter stamps, arrows move, Esc ends",
        "  pixels show|hide|clear      show or hide the pixels, also in exports, or remove them all",
        "Output (the Out tab): a frame over the drawing that crops what is exported; the drawing stays as it is",
        "  out <file.png|file.svg>     export what is in the frame (or Export PNG and Export SVG in the tab)",
        "  out size <WxH>, out scale <n>  the size of the picture, and its pixels for each tile pixel",
        "  out at <x,y>, out center    move the frame: its corner in tile pixels, or to the middle (or drag it; arrows",
        "                              move it one pixel, Shift+arrows ten)",
        "  out lines on|off            see-through lines through the middle of the frame, to center it; not exported",
        "  out style square|gap|rounded, out edge <#rrggbb>|auto  how pixels are drawn; the color past the drawing",
        "Other",
        "  undo, redo                  (Ctrl+Z, Ctrl+Y)",
        "  zoom in|out|reset|fit|<n>   zoom the drawing (Ctrl+wheel, Ctrl+plus, Ctrl+minus, Ctrl+0, or - + Fit",
        "                              under it): n screen pixels a tile pixel; the panel keeps its size",
        "  ui size in|out|reset|<size> the size of the whole screen's text (the font size, 6 to 72)",
        "  quit                        close the app (asks y/n first when there are unsaved changes)",
        "File names may contain spaces; ~ is the home folder. Quote a name to end it early: \"my file.png\".",
        "Mouse: left paints, Alt+left erases, right picks tile and colors;",
        "  middle drag, Ctrl+left drag or wheel scrolls (Shift: sideways). In the Pre tab, left picks a color to change.",
        "  In the Pixel tab, left uses the tool, Alt+left erases and right picks a color.",
        "  In the Out tab, left moves the frame.",
        "Keys: Ctrl+arrows scroll, PageUp/PageDown, Up/Down for earlier commands, F1 toggles this help.",
        "  Tab completes a file or folder name after open, save, export, colors from, tiles, savetiles, stamp, out;",
        "  Tab again goes through the matches when there are several.",
        "Buttons above the message line write a command to run with Enter or change first: Open, Save,",
        "  Export PNG, Export SVG and Colors from write one for this drawing or the file open, else an example;",
        "  a click again writes an earlier one. Help opens this help.",
        "  In this help, the wheel, PageUp/PageDown and the arrow buttons at the right scroll it.",
        "  Close, Esc or a click closes it.",
    ];

    private void DrawHelp(ScreenLayout layout)
    {
        var view = layout.View;
        using var clip = canvas.PushClip(view);
        var rows = layout.HelpRows;
        var last = Math.Max(0, _helpLines.Length - rows);
        _helpTop = Math.Clamp(_helpTop, 0, last);
        for (var i = 0; i < rows && _helpTop + i < _helpLines.Length; i++)
        {
            var line = _helpLines[_helpTop + i];
            var heading = !line.StartsWith(' ');
            canvas.Write(view.X + 1, view.Y + 1 + i, line, new CellStyle(heading ? UiColors.Accent : UiColors.Text, UiColors.Panel));
        }

        // Close needs no hit test: a click anywhere on the help but on the scroll buttons closes it.
        canvas.Write(layout.HelpCloseColumn, view.Y, " Close ", UiColors.ButtonActive);

        // The scroll buttons show only when the help is longer than the view; one that cannot scroll further is dimmed.
        if (last > 0)
        {
            var button = UiColors.Button;
            var dimmed = UiColors.ButtonDim;
            canvas.Write(layout.HelpButtonColumn, view.Y + 1, " \u25B2 ", _helpTop > 0 ? button : dimmed);
            canvas.Write(layout.HelpButtonColumn, view.Y + rows, " \u25BC ", _helpTop < last ? button : dimmed);
        }
    }
}
