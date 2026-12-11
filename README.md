# Tileset Monk

A proof of concept for turning pictures into tile art. Define a small tileset of one-bit tiles (3 x 5 pixels), let the converter
pick a palette and the best tile and two colors for every cell, touch up the result by hand, and export it as SVG or PNG.
Runs on Windows and Linux (.NET 10). The window is drawn with AsciiCanvas, which is part of this repository, changed for
Tileset Monk ([docs/ASCIICANVAS.md](docs/ASCIICANVAS.md); licenses in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)).

```powershell
dotnet run --project src/TilesetMonk.App -- test-data/mosaic.png
```

## Use the app

A tile with a shape always gets two colors that look different, so the shape stays visible. Flat areas of a picture get an
empty tile if the tileset has one; without one, they show a tile's shape in two neighbouring colors.


Type commands in the line at the bottom (F1 shows them all; when the help is longer than the window, the wheel, PageUp/PageDown and the ▲ and ▼ buttons at the right scroll it):

| Command | What it does |
|---|---|
| `open <file>` | Open a project (`.tmonk`) or convert a picture |
| `convert`, `render` | Convert the picture again, with the tileset shown: after choosing another tileset, to see the picture in its tiles |
| `tab pre\|tiles` | Show a tab of the panel (or click it): Tiles has the tiles, palettes and drawing tools, Pre the preprocessing |
| `pre dark\|mid\|bright <n>`, `pre saturation <n>`, `pre sharpen <n>`, `pre reset` | Lighten (up to 100) or darken (down to -100) the dark, middle or bright tones of the picture, make the colors more saturated (up to 100, double) or less (down to -100, gray), and sharpen the contours (0-100); also - and + in the Pre tab (Shift+click for steps of 20) |
| `process` | Convert the picture again with the preprocessing (or Process in the Pre tab); asks y/n first when unsaved changes would be lost |
| `tiles <folder\|file.tiles> [pattern]` | Add a tileset from a file or from tile pictures, such as `tiles test-data tile-example*.png`; with a picture open, the picture is converted again with it |
| `tileset next\|prev\|<n>` | Show another tileset to paint with; also < and > under the tiles, where the panel shows which one of how many (`2/10`) |
| `tileset add`, `tileset delete` | Add a copy of the tileset shown (also + under the tiles), to change its tiles and keep the original; or delete the tileset shown |
| `palette next\|prev\|<n>` | Show another palette to paint with; also < and > under the palette, where the panel shows which one of how many |
| `palette add`, `palette delete` | Add a copy of the palette shown (also + under the palette), to change its colors and keep the original; or delete the palette shown |
| `grid <columns> [rows\|auto]`, `colors <n>` | Grid size and palette size; the picture is converted again. In the panel, Grid: - and + choose a size (Shift+click halves or doubles), and Resample converts again (a drawing without a picture is scaled instead). When there are unsaved changes, which converting again would lose, Resample asks y/n first |
| `edit [n]`, `newtile [name]` | Edit a tile's pixels (or right-click a tile in the panel) |
| `tile <n>`, `fg <n>`, `bg <n>`, `brush all\|tile\|colors` | Choose the brush |
| `swap` | Swap the brush's foreground and background colors; also the `/` button by the palette |
| `random on\|off` | Paint a random tile in each cell, never an empty one, to fill an area; also the Random button under the tiles |
| `color <n> [#rrggbb]` | Change a color of the palette shown, in the cells painted with it; without a color, or with Ctrl+click on a color in the panel, open the color editor |
| `colors from <file>` | Take the palette of another picture or project as the picture palette, and keep it: the tiles stay as they are, and the cells painted from the picture palette or the palette shown get the nearest new colors (`colors <n>` goes back to fitting a palette to the picture) |
| `saturation <change>`, `hue <change>`, `lightness <change>` | Change the whole palette shown, and the cells painted with it: percent of saturation, degrees of hue, points of lightness (`saturation -20`). In the panel, click Sat, Hue or Light under "Adjust palette", then - and +. The three totals stay until the palette is changed another way (a new conversion, a color edited), and Reset or `adjust reset` goes back to the original colors |
| `tiles reset` | Add the built-in tiles as a tileset |
| `empty <color> [<old color>]` | Give every empty cell (a cell that shows no tile shape) one color, or only those in the old color; a palette number or `#rrggbb` (a new color is added to the palette). Point at a cell to see its color numbers in the status bar |
| `canvas [color]` | The canvas color: the color most empty cells show, such as the background of a drawing. Gives those cells another color, a palette number or `#rrggbb`; without a color, or with the color button under "Canvas" in the panel, open the color editor |
| `outline on\|off`, `outline color [#rrggbb]`, `outline width <n>` | A thin line inside the edge of every tile's shape, on screen and in exports; also On/Off, - and + for the width, and a color button that opens the color editor, under "Outline" in the panel |
| `save [file.tmonk]`, `savetiles <file.tiles>` | Save the project or the tileset shown |
| `export <file.svg\|file.png> [style=square\|gap\|rounded] [scale=N]` | Export |
| `zoom in\|out\|reset\|<size>` | Bigger or smaller cells; also Ctrl+wheel, Ctrl+plus, Ctrl+minus and Ctrl+0 |
| `undo`, `redo`, `quit` | |

File names may contain spaces without quotes (`open C:\Pictures\my city.png`, `export my city.svg style=rounded`); `~` is
the home folder. Decimal numbers take a point or a comma (`outline width 0.2` or `0,2`).

A drawing can use tiles from several tilesets: painting with a tile from the tileset shown adds it to the drawing, and cells
painted earlier keep their tiles when you show another tileset. Changing a tile in the tile editor changes it in the tileset
and in the cells painted with it. Converting a picture uses the tileset shown.

Palettes work the same way. Painting with a color of the palette shown adds it to the drawing, and changing a palette's colors
(the color editor, Sat, Hue and Light) changes the cells painted from that palette, never cells painted from another one. So
to try other colors without changing what is drawn, add a copy with + under the palette and change the copy. Converting a
picture or opening a project gives the picture palette, which the next conversion replaces; copy it with + to keep it.

The Pre tab prepares the picture before converting. The converter shrinks the picture to 3 x 5 samples for every cell and fits
the tiles to them; the Pre tab changes those samples. Dark, Mid and Bright lighten or darken the dark, middle and bright tones
(black and white stay as they are, and colors keep their hue), Sat makes the colors more or less saturated, and Sharpen makes contours clearer, so differences between
dark and light tones come out in the tile shapes. While the Pre tab is shown, the view shows the samples: two in each screen
cell, one above the other, in up to 200 colors, so the view is wider and higher than the drawing (scroll it as usual). Process
converts the picture with the settings and shows the Tiles tab. The settings are saved with the project, and every conversion
uses them (`render`, Resample, `grid`).

The tilesets and palettes (but not the picture palette) are saved in a `data` folder next to the program (or in your application data, when the program folder cannot be
written to) and come back at the next start. So do the last 25 commands typed (`history.txt` there): Up and Down recall them.

The color editor shows the color, the color chosen so far, the palette, and variations around the chosen color: hue to the
left and right, lighter and darker up and down, and a row from less to more saturated. Click a palette color to start from it,
and click a variation (or use the arrow keys and PageUp/PageDown) to go there; the picture shows the new color while you
choose. Enter or a click on New uses it, Esc cancels. The color button by Outline (or `outline color` without a color) opens
the editor for the outline color, and using a color there switches the outline on.

Mouse: left paints, Alt+left erases (a blank tile in the canvas color), right picks a cell's tile and colors, middle drag, Ctrl+left drag or the wheel scrolls. In the panel, left-click a tile to
paint with it and right-click it to edit it; left-click a color for the foreground, right-click for the background.

## Projects

- `src/TilesetMonk.Core`: tiles, palette fitting, conversion, project files, SVG and PNG export (no UI)
- `src/TilesetMonk.App`: the app
- `tests/`: xUnit tests for both
