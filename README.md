# Tileset Monk

A proof of concept for turning pictures into tile art. Define a small tileset of one-bit tiles (3 x 5 pixels), let the converter
pick a palette and the best tile and two colors for every cell, touch up the result by hand, and export it as SVG or PNG.
Runs on Windows and Linux (.NET 10), drawn on [AsciiCanvas](../_ASCII-CANVAS), which must sit in the sibling folder.

```powershell
dotnet run --project src/TilesetMonk.App -- test-data/mosaic.png
```

## Use the app

Type commands in the line at the bottom (F1 shows them all):

| Command | What it does |
|---|---|
| `open <file>` | Open a project (`.tmonk`) or convert a picture |
| `tiles <folder\|file.tiles> [pattern]` | Load a tileset, such as `tiles test-data tile-example*.png` |
| `grid <columns> [rows\|auto]`, `colors <n>` | Grid size and palette size; the picture is converted again |
| `edit [n]`, `newtile [name]` | Edit a tile's pixels (or right-click a tile in the panel) |
| `tile <n>`, `fg <n>`, `bg <n>`, `brush all\|tile\|colors` | Choose the brush |
| `color <n> <#rrggbb>` | Change a palette color everywhere it is used |
| `empty <color> [<old color>]` | Give every empty cell (a cell that shows no tile shape) one color, or only those in the old color; a palette number or `#rrggbb` (a new color is added to the palette). Point at a cell to see its color numbers in the status bar |
| `outline on\|off`, `outline color <#rrggbb>`, `outline width <n>` | A thin line inside the edge of every tile's shape, on screen and in exports |
| `save [file.tmonk]`, `savetiles <file.tiles>` | Save the project or the tileset |
| `export <file.svg\|file.png> [style=square\|gap\|rounded] [scale=N]` | Export |
| `zoom in\|out\|reset\|<size>` | Bigger or smaller cells; also Ctrl+wheel, Ctrl+plus, Ctrl+minus and Ctrl+0 |
| `undo`, `redo`, `quit` | |

File names may contain spaces without quotes (`open C:\Pictures\my city.png`, `export my city.svg style=rounded`); `~` is
the home folder. Decimal numbers take a point or a comma (`outline width 0.2` or `0,2`).

Mouse: left paints, right picks a cell's tile and colors, middle drag or the wheel scrolls. In the panel, left-click a tile to
paint with it and right-click it to edit it; left-click a color for the foreground, right-click for the background.

## Projects

- `src/TilesetMonk.Core`: tiles, palette fitting, conversion, project files, SVG and PNG export (no UI)
- `src/TilesetMonk.App`: the app
- `tests/`: xUnit tests for both
