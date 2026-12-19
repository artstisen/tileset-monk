# AsciiCanvas in Tileset Monk

Tileset Monk draws its window with AsciiCanvas, a grid of character cells with an Avalonia host. The canvas is kept in this
repository and changed for Tileset Monk; changes made here do not go back to AsciiCanvas.

| Folder | What it is |
|---|---|
| `src/AsciiCanvas.Core` | Cells, the canvas, drawing, input events, the text terminal; no UI dependency |
| `src/AsciiCanvas.Avalonia` | The `CanvasView` control, the `CanvasApp` window host and the embedded fonts |
| `tests/AsciiCanvas.Core.Tests` | Tests of the core |

The namespaces stay `AsciiCanvas` and `AsciiCanvas.Avalonia`. The demo, the editor sample and the packaging settings of
AsciiCanvas are left out. AsciiCanvas is MIT licensed, and the fonts are under the SIL Open Font License; see
[THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md).

## Where it came from

AsciiCanvas (https://github.com/artstisen/AsciiCanvas) at `d3fd3d7` (8 December 2026), with the changes Tileset Monk needed
merged in. In the AsciiCanvas repository, branch `tileset-monk` holds that code (merge commit `f3e726e`), so it can be
compared with AsciiCanvas there; the small fixes listed below were made here afterwards.

## How it differs from AsciiCanvas

- **Custom glyphs**: `CellCanvas.SetGlyph` gives a rune in the Private Use Area (U+E000-U+F8FF) a one-bit `CellBitmap`,
  which the renderer paints from rectangles. Glyphs are published by `Present()` with the frame (`FrameInfo.Glyphs`).
- **Full 256-entry palettes**: a `ColorPalette` can set all 256 colors, not only the 16 standard ones.
- **The palette is published with the frame**: `CellCanvas.Palette` keeps the AsciiCanvas API, but a change is shown from
  the next `Present()` (`FrameInfo.Palette`), so cells drawn for a palette and the palette appear together. Tileset Monk
  sets a palette for every frame; the host only follows the window background, and only when that color changes.
- **Glyph outline**: `CellCanvas.GlyphOutline` draws a line along the inside edge of every custom glyph's shape.
- **Picture layer**: `CellCanvas.PictureLayer` (`PictureLayer`, `CanvasPicture`) shows an image under the cells of an area
  of the grid, scaled (screen pixels per picture pixel, fractions allowed) with sharp pixel edges and scrolled by an offset
  in picture pixels. It is published with `Present()` (`FrameInfo.PictureLayer`). The host draws it on the default
  background before the cells; inside the area, cells with the default background are not painted (nor the texture), so the
  picture shows through, and cells with another background and all text are drawn over it. The host keeps a bitmap of the
  picture and makes it again only for a new `CanvasPicture` object.
- **Pixel positions**: `MouseEvent.PixelX` and `PixelY` give the pointer's distance from the grid's top-left corner in
  device-independent pixels, and the host reports the size of a cell (`CellCanvas.CellSize`, `ReportCellSize`), so a program
  can place things in finer steps than cells (`PictureLayer.PictureAt`). With `CellCanvas.ReportsPixelMoves` the host posts
  every pointer move, not only those into another cell.
- **Plus and minus keys**: `Key.OemPlus`, `Key.OemMinus`, `Key.Add` and `Key.Subtract`, for the zoom shortcuts.
- **Wheel fractions**: touchpads and fine wheels send small fractions of a notch, which are added up to whole ones (`WheelSteps`)
  before they are posted as `MouseAction.Wheel`, instead of each counting as a notch.
- **Small fixes after copying**: an unused variable, a hidden variable name and an assignment ReSharper found, and three test
  files moved into the `AsciiCanvas.Tests` namespace.

`FontSize`, `FontName`, the texture, the cell frame, the terminal regions and pinned rows are as in AsciiCanvas.

## Checks

The canvas is built, tested and formatted with the rest of the solution. ReSharper's inspection hides a few kinds of
findings for these projects only (`*.csproj.DotSettings` next to each project file), because ReSharper sees only this
solution and misjudges public API that Tileset Monk does not use: accessors and record members no one reads here, default
values stated on purpose, and in the tests closures over disposed objects that the tests use on purpose.
