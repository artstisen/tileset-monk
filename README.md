# Tileset Monk

![Tileset Monk: a bearded monk drawn in tiles, framed by bands of tile patterns](docs/social.png)

Tileset Monk makes tile art, from a picture or from scratch:

- **Convert a picture**: define a small tileset of one-bit tiles (3 x 5 pixels), and let the converter pick a palette, and the best
  tile and two colors for every cell
- **Draw directly** with tiles, and with single pixels on top of them, on an empty canvas or to touch up a converted picture
- **Export** as scalable vector graphics (SVG), which stay sharp at any size, or as PNG

It runs on Windows and Linux. .NET 10 is built into the program, so nothing else has to be installed. The window is drawn
with AsciiCanvas, which is part of this repository, changed for Tileset Monk. The code is written in C# with the rules of
[CSharp Coding Kit](https://github.com/artstisen/csharp-coding-kit).

To run it from the source code instead, you need the .NET 10 SDK:

```powershell
dotnet run --project src/TilesetMonk.App -- path/to/picture.jpg
```

## Screenshots

| | |
|---|---|
| ![The mountain at Machu Picchu in tiles that look like stones](docs/screenshots/outline.png)<br>**Outline**: the mountain at Machu Picchu, with a thin line around every shape | ![Two tilesets side by side: shapes, and letters with digits](docs/screenshots/manager.png)<br>**Tileset manager**: arrange tiles, and take tiles from other sets |
| ![A tile of 3 x 5 pixels, enlarged, with a preview](docs/screenshots/tile-editor.png)<br>**Tile editor**: draw a tile, with a preview beside it | ![Berlin at night, with the television tower in the middle and a smoking chimney at the left](docs/screenshots/river.png)<br>**Tiles tab**: a photo of Berlin at night, converted into tiles |
| ![A street in Berlin at night, with the moon between the houses](docs/screenshots/tiles.png)<br>**Tiles tab, closer**: a street in Berlin. Paint with tiles and colors, and adjust the palette | ![Machu Picchu with the sky changed to orange](docs/screenshots/pre.png)<br>**Preprocessing**: enhance contrast, sharpen the picture, change colors and more before converting to tiles |
| ![A monk drawn in pixels over colored tiles](docs/screenshots/pixel.png)<br>**Pixel tab**: draw pixels over the tiles | ![A frame with center lines around the monk](docs/screenshots/out.png)<br>**Out tab**: crop what is exported, and give the picture a title |
| ![A corner of colored tiles with dark outlines, enlarged](docs/screenshots/detail.png)<br>**Up close**: a manual drawing made in Tileset Monk. Every tile has two colors, here with an outline | ![Berlin at night in tiles with orange-brown outlines](docs/screenshots/outline-color.png)<br>**Colored outline**: the line can have any color |
| ![The color editor over a street in Berlin](docs/screenshots/color-editor.png)<br>**Color editor**: choose a color, and see it in the drawing at once | ![Berlin at night in black and white](docs/screenshots/black-and-white.png)<br>**Black and white**: the same view of Berlin in two colors |
| ![The help with a list of commands](docs/screenshots/help.png)<br>**Help**: F1 shows all commands and keys | The photo of Machu Picchu in Peru was taken on a trip in 2026, the others in Berlin, all by the author of Tileset Monk. |

## Install

Download Tileset Monk from the [releases page](https://github.com/artstisen/tileset-monk/releases).
`<version>` is the version, such as 0.1.0.

**Windows.** Run the installer, `TilesetMonk-<version>-win-x64-setup.exe` (`win-arm64` for a computer with an ARM processor). It
needs no administrator rights, adds Tileset Monk to the start menu and, if you want, opens projects (`.tmonk`) with it, adds it to
"Open with" for pictures and adds the `TilesetMonk` command to the `PATH`. Or unpack the zip anywhere and start `TilesetMonk.exe`. The program is
not signed, so Windows may warn at the first start: choose "More info", then "Run anyway".

**Linux.** Unpack `TilesetMonk-<version>-linux-x64.tar.gz` anywhere (`linux-arm64` or `linux-arm` for a computer with an ARM
processor), and run `sh install-desktop.sh` once in the folder. It needs no root, adds Tileset Monk to the menu of programs with the
monk icon, opens projects with it, adds it to "Open with" for pictures, and adds the command `tilesetmonk`. Run it again after the
folder is moved; `sh install-desktop.sh --remove` takes all of it away. Without the script, start `./TilesetMonk`.

If Linux says "Permission denied", the files have lost the permission to run, as when the archive is unpacked on Windows or on a USB
stick. `sh install-desktop.sh` gives it back to the program, and so does `chmod +x TilesetMonk`. On a drive that cannot hold the
permission, move the folder to your home folder first.

Tileset Monk keeps tilesets, palettes and earlier commands in a folder `data` next to the program, or in your application data when
the program folder cannot be written to. The folder stays when you uninstall Tileset Monk or install a new version.

`TilesetMonk-<version>-checksums.txt` has the SHA256 checksum of each download: `sha256sum -c --ignore-missing` checks them on
Linux, and `Get-FileHash` shows one on Windows.

## Use the app

A tile with a shape always gets two colors that look different, so the shape stays visible. Flat areas of a picture get an
empty tile if the tileset has one; without one, they show a tile's shape in two neighbouring colors.


The buttons above the message line (Open, Save, Export PNG, Export SVG, Colors from) write a command on the command line, to run
with Enter or change first. Open and Colors from write the last one of their kind you ran (also after a restart), else the folder of
the file open. Save and the exports write the last one you ran for this drawing, else a name next to the file open. Without any of
these it is an example. A click again on the same button writes an earlier one. Help opens the help.
Clear starts again with an empty drawing, as when the program starts (the saved tilesets and palettes stay); it asks y/n first
when unsaved changes would be lost, and Ctrl+Z brings the drawing back. The typed `clear` does the same without asking.
Tab completes file and folder names on the command line, as a terminal does; with several matches it completes as far as they
agree and lists them, and Tab again goes through them.

Type commands in the line at the bottom (F1 shows them all; when the help is longer than the window, the wheel, PageUp/PageDown and the ▲ and ▼ buttons at the right scroll it; Close, Esc or a click closes it):

| Command | What it does |
|---|---|
| `open <file>` | Open a project (`.tmonk`) or convert a picture |
| `convert`, `render` | Convert the picture again, with the tileset shown: after choosing another tileset, to see the picture in its tiles. Render on the Random row under the tiles does the same, and asks y/n first when unsaved changes would be lost |
| `tab pre\|tiles\|pixel\|out` | Show a tab of the panel (or click it): Tiles has the tiles, palettes and drawing tools, Pre the preprocessing, Pixel the tools to draw pixels over the tiles, Out the frame that crops exports |
| `out <file.png\|file.svg>` | Export what is in the frame of the Out tab (or Export PNG and Export SVG there) |
| `out size <WxH>`, `out scale <n>`, `out at <x,y>`, `out center`, `out lines on\|off`, `out style square\|gap\|rounded`, `out edge <#rrggbb>\|auto` | Change the frame: the size of the picture, its pixels for each tile pixel, the corner in tile pixels or the middle, the lines that help to center it, how pixels are drawn, and the color where the frame reaches past the drawing |
| `pixels pencil\|erase\|fill\|pick` | The tool of the left mouse button in the Pixel tab (or its button): draw pixels, show the tiles again, fill the area up to the pixels drawn, or take a color from the drawing |
| `stamp <picture>` | Put a small picture on the drawing, pixel for pixel (or Stamp in the Pixel tab) |
| `pixels color <#rrggbb>`, `pixels show\|hide\|clear` | Draw in a color the palette does not have; show or hide the pixels, also in exports, or remove them all |
| `pre dark\|mid\|bright <n>`, `pre contrast <n>`, `pre saturation <n>`, `pre sharpen <n>`, `pre reset` | Lighten (up to 100) or darken (down to -100) the dark, middle or bright tones of the picture, spread its lightness from the average (contrast up to 100) or draw it in (down to -100), make the colors more saturated (up to 100, double) or less (down to -100, gray), and sharpen the contours (0-100); also - and + in the Pre tab (Shift+click for steps of 20) |
| `pre invert on\|off`, `pre color\|gray\|bw` | A negative of the picture; keep the colors, make the picture gray, or black and white (split at the middle lightness, which Mid moves); also Invert and the button next to it in the Pre tab |
| `pre change <#from> <#to> [range]`, `pre change delete <n>`, `pre range <n>` | Change a color of the picture and colors near it (range 1-100, 20 at start), remove a change, or set how far the selected change reaches; or click the view in the Pre tab |
| `process` | Convert the picture again with the preprocessing (or Process in the Pre tab); asks y/n first when unsaved changes would be lost |
| `generate [tiles [variety]]` | Add a tileset made for the picture and show it (or Generate in the Pre tab): up to 4-64 tiles, every two of them at least 1-6 pixels apart; Process converts with it |
| `tiles <folder\|file.tiles> [pattern]` | Add a tileset from a file or from tile pictures, such as `tiles C:\Pictures\tiles tile-*.png`; with a picture open, the picture is converted again with it |
| `tileset next\|prev\|<n>` | Show another tileset to paint with; also < and > under the tiles, where the panel shows which one of how many (`2/10`) |
| `tileset add`, `tileset delete` | Add a copy of the tileset shown (also + under the tiles), to change its tiles and keep the original; or delete the tileset shown |
| `tileset manage` | Open the tileset manager (also Manage under the tiles): the tileset shown at the left with large tiles, and another tileset, the built-in tiles or the built-in letters at the right. Click a tile at the left to select it (it becomes the brush tile), drag it onto another tile to move it there, or click a tile at the right to add a copy of it. Move, Edit, Add empty, Duplicate, Flip H, Flip V, Invert, Clear and Delete work on the tile selected, Copy set and Delete set on the tileset; Left and Right select, Delete deletes, and Esc or Done closes it |
| `tile move <n> <to>`, `tile delete <n>`, `tile duplicate <n>` | Move a tile of the tileset shown to another place, delete it, or put a copy right after it. The drawing keeps the tiles it uses, so no cell changes |
| `tile flip <n> h\|v`, `tile invert <n>`, `tile clear <n>` | Mirror a tile left to right (h) or top to bottom (v), swap its set and clear pixels, or clear them all. As with the tile editor, cells painted with the tile change too |
| `palette next\|prev\|<n>` | Show another palette to paint with; also < and > under the palette, where the panel shows which one of how many |
| `palette add`, `palette delete` | Add a copy of the palette shown (also + under the palette), to change its colors and keep the original; or delete the palette shown |
| `grid <columns> [rows\|auto]`, `colors <n>` | Grid size and palette size; the picture is converted again. In the panel, Grid: - and + choose a size (Shift+click halves or doubles), and Resample converts again (a drawing without a picture is scaled instead). When there are unsaved changes, which converting again would lose, Resample asks y/n first |
| `edit [n]`, `newtile [name]` | Edit a tile's pixels (or right-click a tile in the panel) |
| `tile <n>`, `fg <n>`, `bg <n>`, `brush all\|tile\|colors\|erase` | Choose the brush; in erase mode painting makes cells blank, as Alt+left drag does (for desktops that move windows with Alt+drag). A click on the mode by Brush goes to the next mode |
| `swap` | Swap the brush's foreground and background colors; also the `/` button by the palette |
| `random on\|off` | Paint a random tile in each cell, never an empty one, to fill an area; also the Random button under the tiles |
| `use <n>\|all` | Convert and paint Random tiles with the first n tiles of the tileset shown, or all of them; the use button under the tiles goes round 8, 16, 24 and all. The other tiles are dimmed in the panel but can still be painted with, and the setting is saved with the project |
| `color <n> [#rrggbb]` | Change a color of the palette shown, in the cells painted with it; without a color, or with Ctrl+click on a color in the panel, open the color editor |
| `colors from <file>` | Take the palette of another picture or project as the picture palette, and keep it: the tiles stay as they are, and the cells painted from the picture palette or the palette shown get the nearest new colors. Converting the picture again (Render, Resample, `grid`) keeps it; `colors <n>` goes back to fitting a palette to the picture, and opening another picture fits one to that picture |
| `saturation <change>`, `hue <change>`, `lightness <change>`, `brightness <change>`, `contrast <change>` | Change the whole palette shown, and the cells painted with it: percent of saturation, degrees of hue, points of lightness (`saturation -20`), and percent of brightness (middle tones lighter or darker; black and white stay) and of contrast (lightness spread from the palette's average, or drawn to it). In the panel, click Sat, Hue, Light, Bright or Contrast under "Adjust palette", then - and +. The totals stay until the palette is changed another way (a new conversion, a color edited), and Reset or `adjust reset` goes back to the original colors |
| `tiles reset` | Add the built-in tiles (24) as a tileset. As with `tiles <file>`, the picture is converted with them; when that would lose unsaved changes, it asks y/n first, and n only adds the tiles |
| `tiles letters` | Add the letters A to Z and the digits 0 to 9 as a tileset, after an empty tile (37 tiles), for text and ASCII-art pictures |
| `fill` | Give every empty cell (a cell that shows no tile shape) a random tile, for texture on flat areas: the background keeps the color of the cell, and the tile is drawn a little lighter (a little darker on a nearly white cell). The tiles come from the tileset shown, as many as the use button says. Also Fill blanks under Outline in the panel. Ctrl+Z undoes it |
| `fill auto on\|off` | Fill the empty cells each time a picture is opened or converted (on at start); also the box by Fill blanks in the panel. With it off, pictures keep their empty cells, and Fill blanks fills them when you want |
| `fill offset <0.1-10>` | How much the tiles in filled cells stand out from the color of the cell, in steps of 0.1: 0.1 is the smallest difference a color can have, 3 the start value, 10 clearly visible. The cells filled before change at once and keep their tiles. Also Offset under Fill blanks in the panel (Shift+click steps by 1) |
| `empty <color> [<old color>]` | Give every empty cell (a cell that shows no tile shape) one color, or only those in the old color; a palette number or `#rrggbb` (a new color is added to the palette). Point at a cell to see its colors in the status bar: the numbers in the palette shown, or `#rrggbb` for a color that is not in it |
| `canvas [color]` | The canvas color: the color most empty cells show, such as the background of a drawing. Gives those cells another color, a palette number or `#rrggbb`; without a color, or with the color button under "Canvas" in the panel, open the color editor |
| `outline on\|off`, `outline color [#rrggbb]`, `outline width <n>` | A thin line inside the edge of every tile's shape, on screen and in exports; also On/Off, - and + for the width, and a color button that opens the color editor, under "Outline" in the panel |
| `save [file.tmonk]`, `savetiles <file.tiles>` | Save the project or the tileset shown (`.tmonk` or `.tiles` is added when you leave it out). Saving and exporting ask y/n before they replace a file, but not the project open or a file already written for this drawing, and never replace the picture the drawing is made from |
| `export <file.svg\|file.png> [style=square\|gap\|rounded] [scale=N]` | Export. `scale` is the number of output pixels for each tile pixel (8 without it) |
| `export <file> size=1280x640 [edge=#101010]` | Export a picture of exactly that size, such as GitHub's social image: the drawing is as large as fits in whole pixels, in the middle, with `edge` as the color around it (without it, the background color most cells have, or the grout) |
| `export <file> size=1280x640 scale=8 [at=12,30]` | Crop: the picture is a frame of that size over the drawing, at 8 output pixels for each tile pixel. It is in the middle of the drawing, or has its top-left corner at a tile pixel (`at`, also negative). The drawing itself is not cropped |
| `metadata title\|author\|copyright <text>`, `metadata`, `metadata clear` | Texts written into exported files, next to the name and version of Tileset Monk; show them, or remove them (one without its text, or all). The title is saved with the project, the author and the copyright with the app. Nothing else about you or your computer is written |
| `zoom in\|out\|reset\|fit\|<n>` | Zoom the drawing (n screen pixels a tile pixel, 0.25 to 64), apart from the panel and the command line; also Ctrl+wheel (around the pointer), Ctrl+plus, Ctrl+minus, Ctrl+0 and the - , + and Fit buttons under the drawing. Tile pixels are square on the screen |
| `ui size in\|out\|reset\|<size>` | The size of the text of the whole screen (the font size, 6 to 72) |
| `undo`, `redo` | Also Ctrl+Z and Ctrl+Y |
| `quit` | Close the app; as closing the window, it asks y/n first when there are unsaved changes |

File names may contain spaces without quotes (`open C:\Pictures\my city.png`, `export my city.svg style=rounded`); `~` is
the home folder. Decimal numbers take a point or a comma (`outline width 0.2` or `0,2`).

A drawing can use tiles from several tilesets: painting with a tile from the tileset shown adds it to the drawing, and cells
painted earlier keep their tiles when you show another tileset. Changing a tile in the tile editor changes it in the tileset
and in the cells painted with it. Converting a picture uses the tileset shown.

Palettes work the same way. Painting with a color of the palette shown adds it to the drawing, and changing a palette's colors
(the color editor, Sat, Hue, Light, Bright and Contrast) changes the cells painted from that palette, never cells painted from another one. So
to try other colors without changing what is drawn, add a copy with + under the palette and change the copy. Converting a
picture or opening a project gives the picture palette, which the next conversion replaces; copy it with + to keep it.

The Pre tab prepares the picture before converting. The converter shrinks the picture to 3 x 5 samples for every cell and fits
the tiles to them; the Pre tab changes those samples. Dark, Mid and Bright lighten or darken the dark, middle and bright tones, Contrast spreads the lightness from the picture's average or draws it in
(black and white stay as they are, and colors keep their hue), Sat makes the colors more or less saturated, and Sharpen makes contours clearer, so differences between
dark and light tones come out in the tile shapes. While the Pre tab is shown, the view shows the samples, one pixel for each
tile pixel, in their exact colors, with the zoom and the scroll of the drawing. Process
converts the picture with the settings and shows the Tiles tab. The settings are saved with the project, and every conversion
uses them (`render`, Resample, `grid`).

Invert makes a negative of the picture. The button next to it switches between Color, Gray and B&W: B&W makes every sample
black or white, split at the middle lightness, and Mid moves the split (more white when raised). Black and white comes last,
after sharpening, so each cell has two colors and the tiles show the shapes clearly.

To change a color of the picture, click it in the view (Ctrl+drag, the middle button or the wheel scrolls the view in the
Pre tab), choose the new color in the color editor (the view shows it while you choose) and press Enter. Colors near the
clicked one move too, as far as Range says, the nearest the most, so shading and texture stay. The change works on the
picture's own colors, first of all steps, so Invert, the tones and Sat still apply after it. Up to 8 changes are kept, listed
under "Color changes": click a row to select it for Range, its new color to choose again, and x to remove it.

The tilesets and palettes (but not the picture palette) are saved in a `data` folder next to the program (or in your application data, when the program folder cannot be
written to) and come back at the next start. So do the last 50 commands typed (`history.txt` there): Up and Down recall them.

The color editor shows the color, the color chosen so far, the palette, and variations around the chosen color: hue to the
left and right, lighter and darker up and down, and a row from less to more saturated. Click a palette color to start from it,
and click a variation (or use the arrow keys and PageUp/PageDown) to go there; the picture shows the new color while you
choose. Hex, next to New, takes a color code typed on the command line (`#rrggbb`; Enter takes it, Esc stops typing and keeps the editor open). Done, Enter or a click on New uses the color, Esc cancels. The color button by Outline (or `outline color` without a color) opens
the editor for the outline color, and using a color there switches the outline on.

Mouse: left paints, Alt+left (or the brush in erase mode) erases (a blank tile in the canvas color), right picks a cell's tile and colors, middle drag, Ctrl+left drag or the wheel scrolls. In the panel, left-click a tile to
paint with it and right-click it to edit it; left-click a color for the foreground, right-click for the background. The panel
shows three rows of tiles: a larger tileset scrolls with the wheel over the tiles or the ▲ and ▼ at their right, and the brush
tile is always scrolled into view. The tileset manager shows all tiles at once.

## Draw pixels over the tiles

The Pixel tab draws on a transparent layer over the tiles, with one pixel for each tile pixel. The tiles stay as they are: erase a
pixel and the tile shows again. Choose a color in the palette, then drag with the pencil. Erase (or Alt+left with any tool)
makes pixels transparent, Fill colors the area up to the pixels drawn, such as the inside of a closed line, and Pick, or the right mouse button, takes a color from the
drawing. Pixels keep their color when the palette changes. The box by "show" hides the layer, also in exports.

Stamp puts a small picture, such as a figure drawn in another program, over the tiles in the colors it has. It follows the mouse:
click to put it down, as often as you like, and press Esc when you are done. The arrow keys move it one pixel (Shift: ten), and
Enter puts it down there. Transparent parts of a PNG stay transparent. Pixel art that was saved enlarged is brought back to one
pixel for each.

Converting the picture again keeps the pixels in their place; a smaller grid cuts off those outside it. They are saved with the
project.

## Crop what is exported

The Out tab shows a frame over the drawing: what is in it is exported, at exactly the size you choose, such as 1280 x 640 for
GitHub's social image. < and > go through common sizes, and a click on the size lets you type another. Scale is the number of
output pixels for each tile pixel: a larger scale covers less of the drawing. Drag the frame with the mouse, or move it with the
arrow keys. The see-through lines through the middle help to center the frame on a part of the drawing; switch them off with the
box "center lines". They are never exported. Where the frame reaches past the drawing, the edge color fills the picture. The view always shows square pixels; Square, Gap
and Rounded choose how the file is drawn.

The drawing itself is never cropped, and the frame is saved with the project, so you can export the same picture again.

Under "Metadata" you see the texts that go into the exported file, where anyone can read them: click the title, the author or
the copyright to change it. The program's name and version are always there. The date, file names and your user name are not.

## How a picture becomes tiles

A conversion follows fixed rules: the same picture, tileset and settings always give the same result, but for empty cells: Fill
blanks, which fills them after each conversion while its box is checked, chooses tiles at random, as the Random button does.

1. **Samples.** The picture is shrunk so that every cell covers one sample for each tile pixel (3 x 5 for the built-in
   tiles). Each sample is the average color of the part of the picture it covers, so no detail is skipped. Then the settings
   of the Pre tab are applied to the samples.
2. **Palette.** The converter picks the palette from all the samples: it splits the colors into groups until there are as
   many as the palette size (median cut), then improves the groups 8 times by moving each color to the group whose average is
   nearest (k-means). The palette is sorted from dark to light. A kept palette (after `colors from`, or after its colors were
   changed by hand) is used as it is instead, when the same picture is converted again; a picture opened gets a palette fitted
   to it.
3. **Tile and colors for each cell.** For a cell, the converter tries every tile of the tileset. The foreground is the palette
   color nearest to the average of the samples under the tile's set pixels, and the background the one nearest to the average
   under its clear pixels. Then it adds up how far each sample is from the color its pixel would get. The tile with the
   smallest total wins (on a tie, the lowest tile number), so a tile is chosen because its shape follows where the cell is
   light and where it is dark.
4. **Visible shapes.** A tile with a shape never gets two colors that look the same, because its shape would disappear: its
   foreground becomes the next palette color that looks different, and the error in step 3 is counted with that color. So
   flat areas get an empty tile if the tileset has one, and otherwise a tile's shape in two neighbouring colors.

Colors are compared by their red, green and blue differences, weighted 2:4:3 (the eye is most sensitive to green and least
to red), and averaged in sRGB.

This is why the Pre tab helps: more contrast and sharper contours make the light and dark parts inside a cell differ more,
so a tile whose shape follows them wins more clearly over a flat one.

### Generate a tileset for a picture

Generate in the Pre tab makes a tileset for the picture open, with the rules above, so the tiles fit that picture well:

1. Every cell's samples, split into those darker and those lighter than the cell's average, give the shape that would fit
   that cell best. Cells with almost no contrast want an empty tile.
2. The tileset starts with an empty tile and the most common shapes, weighted by their contrast.
3. Then, up to 12 rounds: every cell gets the tile that fits it best (step 3 above), and every tile takes the shape most of its
   cells want, pixel by pixel. A lone pixel needs a clear majority, so tiles stay shapes rather than scattered pixels.
4. Variety keeps the tiles apart: every two tiles differ by at least that many pixels. A tile too close to another, or one no
   cell uses, gets the shape of the cell fitted worst, so rarer details get a tile too. A tile and its inverse count as one
   shape, because the two colors can swap.

The result depends only on the picture and the settings. The new tileset is added after the others and shown (the tilesets
you have are not changed), the most used tiles first; Process converts the picture with it, and Ctrl+Z removes it. A picture
with fewer different shapes than asked for gets fewer tiles.

## Projects

- `src/TilesetMonk.Core`: tiles, palette fitting, conversion, project files, SVG and PNG export (no UI)
- `src/TilesetMonk.App`: the app
- `src/AsciiCanvas.Core` and `src/AsciiCanvas.Avalonia`: the canvas the app is drawn with ([docs/ASCIICANVAS.md](docs/ASCIICANVAS.md))
- `tests/`: xUnit tests for the canvas, the library and the app
- [CHANGELOG.md](CHANGELOG.md): what changed in each version
- `publish.ps1`: builds the releases in `publish/release` (PowerShell 7.3 or later, Python, and Inno Setup 6 for the installers)

## License

Tileset Monk is under the [MIT License](LICENSE). The software it is made with has other licenses: see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and `THIRD-PARTY-NOTICES.txt` in each release.
