@AGENTS.md

# Tileset Monk

> Project memory for Claude Code. The rules on texts, files and publishing are in `AGENTS.md` (above); where they differ from the kit rules, `AGENTS.md` comes first.
> Shared .NET rules are loaded automatically from `.claude/rules/csharp-coding-kit/` (CSharp Coding Kit, version in `.claude/csharp-coding-kit/kit.json`). Don't edit them; put project-specific decisions here.

## Project context

- **What it is:** a proof of concept that turns pictures into tile art. You define a small tileset (12-24 one-bit tiles of 3 x 5 pixels), convert a picture into a grid of tiles with two palette colors each, adjust tiles and colors by hand, and export SVG or PNG.
- **Type:** class library (`TilesetMonk.Core`), desktop app (`TilesetMonk.App`), the AsciiCanvas libraries it is drawn with (`AsciiCanvas.Core`, `AsciiCanvas.Avalonia`) and tests.
- **Target:** net10.0 / C# 14, Windows and Linux.
- **Architecture:** `Core` has no UI dependency. The app shows a document on an AsciiCanvas `CellCanvas`: document tile i is the custom glyph U+E000 + i (`CellCanvas.SetGlyph`; the panel's tiles are U+E100 + i) and the document palette goes into the canvas palette (`CellCanvas.Palette`, 256 entries). AsciiCanvas is part of this repository, changed for Tileset Monk; changes made here do not go back to the AsciiCanvas repository (see [docs/ASCIICANVAS.md](docs/ASCIICANVAS.md) and [AsciiCanvas](#asciicanvas) below).
- **Database:** none

## Solution layout

```
src/
  AsciiCanvas.Core/        cells, canvas, drawing, input events, text terminal (from AsciiCanvas, changed here)
  AsciiCanvas.Avalonia/    CanvasView control, CanvasApp host, embedded fonts (from AsciiCanvas, changed here)
  TilesetMonk.Core/        tiles, palette fitting, converter, project files, SVG/PNG export
  TilesetMonk.App/         the window: Session (state, undo), MonkApp (input, commands, drawing), ScreenLayout (geometry)
tests/
  AsciiCanvas.Core.Tests/  xUnit v3; the canvas core
  TilesetMonk.Core.Tests/  xUnit v3; uses the pictures in test-data/
  TilesetMonk.App.Tests/   command line, session (paint, undo, pick), screen geometry
test-data/                 example tiles (tile-example1..8.png) and pictures (mosaic.png, a screenshot)
docs/ASCIICANVAS.md        where the canvas came from and how it differs from AsciiCanvas
out/                       conversion output from manual runs (git-ignored)
```

## Commands

```powershell
dotnet build
dotnet test                              # xUnit v3 on Microsoft.Testing.Platform (global.json)
dotnet format --verify-no-changes
dotnet list package --vulnerable --include-transitive
dotnet run --project src/TilesetMonk.App -- [project.tmonk | picture] [--font-size=N]
dotnet tool restore                      # once: ReSharper command-line tools
python tools/icon.py                     # draws the app icon again (needs Pillow)
dotnet jb inspectcode TilesetMonk.slnx --no-build --format=Xml --severity=WARNING --output=inspect.xml   # build first; do not commit inspect.xml
```

## Project conventions and overrides

- Build settings for every project, the canvas too: `TreatWarningsAsErrors`, `EnforceCodeStyleInBuild`, `AnalysisLevel` latest-recommended, the same `.editorconfig`. Fix the code instead of lowering a severity.
- **SkiaSharp** decodes and encodes pictures and draws PNG exports. Its version matches what Avalonia uses (one native library in the app); bump SkiaSharp and Avalonia together in `Directory.Packages.props`. `SkiaSharp.NativeAssets.Linux` is referenced for Linux. ImageSharp is not used (license).
- **Colors are 0xRRGGBB `uint`s**, compared with `ColorMath.Distance` (squared RGB weighted 2:4:3). Averaging is done in sRGB, not linear light, which is good enough for a proof of concept.
- **Documents are indexed**: a `TileCell` holds a tile index and two palette indexes, as an AsciiCanvas cell does, so the app can map one to the other directly. Palettes hold at most 256 colors, tilesets at most 256 tiles.
- **Model types are immutable** (`TileMask`, `Tile`, `Tileset`, `Palette`; edits return copies); `TileDocument` is mutable and not thread-safe.
- **Bad files throw, they do not return results**: loaders throw `InvalidDataException` (bad content) or the usual I/O exceptions, and the app catches them where a command runs. This deviates from the kit's Result pattern on purpose: the only expected failures are file reads, and a message is all the user needs.
- Files are culture-independent (`CultureInfo.InvariantCulture`, ordinal sorting).
- **Files are written with `SafeFile.Write`** (temporary file, flush, then replace in one step); see [Files](AGENTS.md#files).

## Coding kit: what applies

The kit is general purpose. For Tileset Monk:

- **Applies in full**: `00-core`, `coding-style`, `async-performance` (no time is used, so no `TimeProvider`), `error-handling` (with the exception below), `security`, `testing`, `packages`, `git-workflow`, and `project-types/class-library` for `TilesetMonk.Core` (which is `IsAotCompatible`, but not packed).
- **Does not apply**: `data-access` (no database), `web-api`, `di-configuration` (no host, DI container, options or HTTP: `Program.cs` builds the app directly) and `logging-observability` (no logging; the app shows messages on the message line). Don't add `Microsoft.Extensions.*` to make those rules fit.
- **Project types not installed**: `desktop-mvvm` assumes XAML, view models, CommunityToolkit.Mvvm and a generic host, and the app is a canvas program without them; `console-cli` is for console tools, and Tileset Monk is a window program.
- **Deviations on purpose**: bad files throw instead of returning a Result (see above); `ProjectJson.cs` holds the JSON records and the source-generated context together, as one small feature file; app types are public for tests (see below).
- **Tests**: one test class per production type (`SvgExporterTests` for `SvgExporter`), sealed, named `Method_Scenario_ExpectedResult`.
- **Input limits**: pictures larger than `ImageFile.MaxPixels` (100 megapixels) are refused from the header, before decoding; project files are read with source-generated JSON into fixed types and checked against the model's limits.

## Domain notes

- **Tile pixels are square**: a cell covers tile-width x tile-height samples. Without explicit rows, `TileConverter.RowsFor` keeps the picture's proportions (rounding half up).
- **Conversion**: box-filter the picture to `columns*tw x rows*th`, fit a palette (median cut, then 8 rounds of k-means on a 15-bit histogram; deterministic, darkest first), then per cell try every tile: fg/bg are the palette colors nearest to the average under set/clear pixels, and the tile with the smallest total distance wins (lowest index on a tie). A tile with a shape (set and clear pixels) never gets two colors that look the same: its foreground becomes the next palette color that looks different, or else the nearest before it (`Palette.Contrasting`, `TileCell.WithVisibleShape`), and the error is counted with that color. So flat areas get an empty tile when the tileset has one, and otherwise show a tile's shape in two neighbouring colors; empty and full tiles keep fg == bg.
- **Tile pictures**: dark opaque pixels are set; light or transparent pixels are clear (`tile-example4.png` uses transparency, the others white).
- **Project files** (`.tmonk`, JSON): tiles as `#.#` rows, palette as `#rrggbb`, cells as one string per row of `tile:fg:bg`. The source picture is stored relative to the project file, with the conversion settings (not a fixed palette), so a conversion can be rerun. Tilesets can be saved alone (`.tiles`).
- **Outline** (`TileOutline`, `TileDocument.Outline`, saved in the project): a line along the inside edge of each tile's shape, where a set pixel meets a clear pixel or the tile edge, with a small square in each inner corner (`TileMask.Outline`). Holes are outlined, touching set pixels have no line between them, each tile is outlined on its own, and a cell whose two colors are the same is outlined too (the outline then shows the shape; an empty tile has none). The width is a part of a tile pixel. Square style draws the strips; the stone styles outline each set stone. On screen AsciiCanvas draws it (`CellCanvas.GlyphOutline`), in the canvas color after the interface colors (`CanvasMapping.OutlineColor`).
- **Export**: SVG uses one user unit per tile pixel, one `<g>` per used tile and `<use>` with a fill per cell (`href`, SVG 2). Styles: `Square` (touching pixels), `Gap` and `Rounded` (stones on grout, the mosaic look).
- **App screen** (`ScreenLayout`): status bar, document view or tile editor, a 26-column panel (tiles, palette, brush, hints), message line, command line. Tile rows in the panel are two apart, because glyphs fill the cells and would merge. Drawing redraws everything after each batch of input; glyphs and palette are published with the same `Present()` as the cells. The help (F1) is drawn in the view from line `_helpTop`; when it is longer than the view, ▲ and ▼ buttons at the first and last help row (`ScreenLayout.HelpButtonAt`), the wheel and PageUp/PageDown scroll it.
- **App colors**: the canvas palette holds the document's colors at 0-239 and the interface's at 240-255 (`UiColors`), so the app caps documents at 240 colors (`Session.MaxColors`); the core allows 256.
- **Undo** keeps up to 100 document snapshots (`TileDocument.Clone`); a paint stroke or tile-editor stroke is one step, taken at the first real change of the stroke.
- **Commands** are parsed by `ParsedCommand`, which keeps where each word was typed: a file name is the rest of the line as typed (spaces kept, quotes removed), for `export` up to the first `name=value` setting, for `tiles` up to a last word with `*` or `?`. `~` is the home folder (`ExpandPath`). Decimals take a point or a comma (`TryParseDecimal`), and messages show numbers with a point whatever the system language.
- **App types are public** (`Session`, `Brush`, `BrushMode`, `CommandLine`, `ParsedCommand`, `ScreenLayout`, `EditorGrid`, `CanvasMapping`, `CellLine`, `TilesetLibrary`, `TilesetStore`, `PaletteLibrary`, `PaletteStore`) only so `TilesetMonk.App.Tests` reaches them without `InternalsVisibleTo`, as in the AsciiCanvas editor sample.
- **Colors are adjusted in OKLCH** (`Oklch`, `ColorMath.ToOklch`/`FromOklch`/`Adjust`/`Vary`), a perceptual space where equal steps look equally big and a hue change keeps the lightness; a color outside sRGB keeps lightness and hue and loses chroma until it fits. `saturation|hue|lightness <change>` change the whole palette (`Session.AdjustPalette`, `Palette.Map`).
- **A kept palette** (`Session.KeepPalette`, saved as `ConversionOptions.KeepPalette`): after `colors from <file>` (`Session.UsePaletteFrom`: a picture's fitted palette or a project's palette becomes the picture palette; it never converts again, so tiles placed or edited by hand stay, and the document colors of the picture palette and of the palette shown become the nearest new colors and belong to the picture palette, with `TileCell.WithVisibleShape` on the cells changed when both colors become one) or any change of the picture palette's colors, converting (also a new picture) uses the picture palette instead of fitting one; `colors <n>` goes back to fitting. The panel shows "sampled" when the palette came from `colors from` (`Session.SampledPalette`, saved as `ConversionOptions.SampledPalette`), also after later edits, and "edited" when a fitted palette was changed by hand.
- **Color editor** (Ctrl+click a swatch, or `color <n>`; for the outline color, the swatch button after the outline's + (`ScreenLayout.OutlineColorColumn`) or `outline color`; for the canvas color, the button under Canvas or `canvas`; `ColorEditor.Target` says which): `ColorEditor` holds the original and the current color and its variations (`ColorMath.Vary`: hue 8 degrees, lightness 0.035, saturation steps); `ColorEditorLayout` places a box at the top-left of the view (old and new, the palette shown laid out as in the panel, 7 x 7 grid, saturation row); a palette click makes that color the current one (`ColorEditor.Pick`), and the box grows with the palette, so a large palette pushes the lower part out of a small view. Using an outline color switches the outline on, and the outline is shown while its color is edited. The picture shows the current color live. The canvas palette is built every frame (`MonkApp.BuildCanvasPalette`): the document's colors, then the colors of the palette shown that no cell uses yet (`_colorSlots` gives each panel color its slot; when the slots run out, the nearest document color stands in, in the panel only), then the editor's 58 swatch colors (`CanvasMapping.PaletteFor` with extra colors), so the editor needs the document at 182 colors or fewer.
- **Palettes** (`PaletteLibrary`, immutable, up to 99, as the tilesets; `Session.Palettes`, `Session.Colors` for the selected one; panel row under the swatches, `ScreenLayout.PaletteSetRow`: < and > go round, `n/count`, + copies; `palette next|prev|<n>|add|delete`): the panel, the brush (`Brush.Foreground` and `Background` are indexes in the selected palette) and the color tools use the selected palette. The document keeps the colors it uses in its own palette, and each document color remembers the palette color that painted it (palette id and index; `Session.DocumentColorOf`): `Session.Paint` adds the brush colors when missing (up to `Session.MaxColors`), and a change of a palette's colors (`SetColor`, `AdjustPaletteFrom`, `UsePalette`, all through `ChangeColors`) changes the document colors painted from it, so cells painted from other palettes, or from a copy, keep their colors; a change of a palette no cell uses leaves the document as saved. The picture palette (`PaletteLibrary.Picture`) is the palette of the picture converted or the project opened: each conversion replaces it (keeping its id) and selects it, and it owns every color of the converted document. It is not saved in the data folder. A color changed for empty cells (`SetCanvasColor` in place) or added by `empty` belongs to no palette. `Pick` selects the palette that painted the foreground. Undo snapshots hold the palettes and the color owners too. The heading says "picture", "sampled" or "edited" for the picture palette, and "saved" for the others.
- **Swap** (the `/` button at the end of the palette heading, `ScreenLayout.SwapColorsColumn`, or `swap`): swaps the brush's foreground and background; the palette is not changed.
- **Random tiles** (`Session.RandomTiles`; the Random button under the tiles, `random on|off`): painting puts a random tile with set pixels in each cell (full tiles count, empty ones never), with the brush colors and mode; mode `colors` paints no tile, so it has no effect. The session takes a `Random` (tests pass a seeded one; the app uses `Random.Shared`).
- **Palette adjustments** (`PaletteAdjuster`; panel "Adjust palette": Sat, Hue, Light, - and +, Reset; and the typed `saturation|hue|lightness` and `adjust reset`): three totals against the original palette, always applied together from it (`Session.AdjustPaletteFrom`), so no rounding builds up and Reset (`Session.UsePalette` with the original object) is exact. Every palette made remembers its totals, so `Refresh` (called before drawing) gives them back after undo/redo; any other palette becomes the new original with the totals at 0. A row of clicks on - or + is one undo step; anything else ends the row but keeps the totals; a typed change is one step.
- **Outline controls** in the panel ("Outline": On/Off, - and + for the width in steps of 0.05 from 0.05 to 0.5; `ScreenLayout.OutlineControlRow`): a width click switches the outline on, and a row of width clicks is one undo step (`Session.SetOutline` with `checkpoint: false` after the first).
- **Grid section** in the panel: - and + choose a column count (about 10% a click, Shift halves or doubles; the heading shows "now > after"), and Resample asks y/n on the command line only when there are unsaved changes it would lose (`Session.HasUnsavedEdits`: dirty, and not a picture just converted with nothing changed after it; otherwise it runs at once) (`Confirmation`: y or Enter yes; n, Esc or a click no; other input ignored; the typed letter of the answer is swallowed, because a key arrives as a key press and as text). Yes runs `Session.Resample`: a picture is converted again (rows from the picture, `RowsForColumns`, using the size cached from the last conversion), a drawing is scaled (`ScaleDocument`: cells repeated or left out). Typed `grid` does not ask.
- **Tilesets** (`TilesetLibrary`, immutable, up to 99; `Session.Library`, `Session.Tiles` for the selected one; panel row under the tiles: < and > go round, `n/count`, + copies; `tileset next|prev|<n>|add|delete`): the panel, the brush (`Brush.Tile` is an index in the selected tileset), the tile editor and converting use the selected tileset. The document keeps the tiles it uses in its own tileset, and each document tile belongs to the tileset that painted it: every tileset has an id (`TilesetLibrary.Ids`, a `Guid`, new for each tileset added, kept while it changes), and the session keeps the id of each document tile (`Session.OriginOf`; none for tiles of a project file or the starting tiles, until a tileset paints or edits them; not saved in the project). `Session.Paint` looks for the brush tile among the document's tiles of the same tileset or of none (same name and pixels, `Tile` record equality) and adds it when missing, so cells painted from other tilesets keep their shapes, also from a copy made with +; a tile of another size, or a document with 256 tiles, is refused. Converting gives every tile to the tileset used. `SetTile` changes the selected tileset's tile and the document's copy of it that belongs to that tileset. `Pick` finds a cell's tile in the tileset that painted it, then in the selected tileset, then in the others (selecting that one). `tiles <file>` and `tiles reset` add a tileset. Undo snapshots hold the document, the library and the tile owners (`Snapshot`), not the selection; tileset-only changes do not mark the document as changed (`Checkpoint(markDirty: false)`). On the canvas, document tiles are glyphs U+E000 + i and the selected tileset's tiles U+E100 + i (`CanvasMapping.PanelRuneFor`).
- **Data folder** (`DataFolder`): `data` next to the program, or "TilesetMonk/data" in the user's application data when the program folder cannot be written to (found by writing a file that deletes itself). The palettes are in `data/palettes/` (`PaletteStore`: `01.colors`, `02.colors`, ... with one `#rrggbb` a line, and `selected.txt`; never the picture palette), read at start (`Session.StartWith(PaletteLibrary)`) and saved as the tilesets are. The tilesets are in `data/tilesets/` (`TilesetStore`: `01.tiles`, `02.tiles`, ... in order and `selected.txt`): read at start (`Session.StartWith`, no undo step; a data folder with only the older `data/tileset.tiles` gets it as tileset 1), and saved with `SafeFile` after each batch of input when the library object changed (only the tilesets that changed; not in the middle of a tile-editor stroke). The last 25 commands typed are kept in `data/history.txt` (`CommandHistory`), one a line, oldest first and newest last: saved with `SafeFile` after each Enter and put in the command line's history at start (`CommandLine.Restore`), so Up recalls them after a restart.
- **Canvas color** (`Session.CanvasColor`: the color most empty cells show; panel section "Canvas" under Grid with a swatch button, `ScreenLayout.CanvasControlRow`, or `canvas [color]`): `Session.SetCanvasColor` changes the empty cells in that color, in one undo step. When they use one palette color that no other cell uses, that palette color is changed, so changing it again adds no colors; otherwise it works as `empty <color> <old color>`. The color editor (`ColorEditorTarget.Canvas`) shows the empty cells in the color chosen so far, in one more canvas slot after the editor's swatches.
- **Empty cells** are cells that show no tile shape: the tile has no set pixels, or the two colors are the same. `empty <color> [<old color>]` (`Session.RecolorEmpty`) gives all of them, or those whose color is the old one, one color in one undo step, and adds a new color to the palette (up to `Session.MaxColors`).
- **Eraser** (Alt+left drag in the drawing): `Session.Erase` makes each cell blank, a tile with no set pixels in one color on both sides. The color is `Session.EraseColor()`, taken once at the start of the stroke: the canvas color, or the brush's background when no cell is empty. The blank tile is the document's tile "blank", added when missing and owned by no tileset (`Guid.Empty` as its origin), so editing a tile never changes erased cells. A stroke is one undo step.
- **Zoom** sets `CellCanvas.FontSize` in steps (`ZoomSteps`, 6 to 72): the window keeps its size and holds more or fewer cells, and the `ResizeEvent` that follows redraws the screen. It zooms the whole screen, panel and command line too; `reset` goes back to the size at start (`--font-size`, default 14).
- **Known app limits**: no prompt for unsaved changes on close; tiles cannot be deleted or reordered; zoom applies to the whole screen, not only the picture; cells are about 0.55 wide to 1 high, so 3 x 5 tiles look slightly tall on screen (exports are exact).
- **The icon is drawn by `tools/icon.py`** (Python with Pillow, as Beeline's icon): a pixel monk on 32 pixels, with a simpler drawing on 16 for the smallest sizes, on Beeline's dark square in its colors. It writes `src/TilesetMonk.App/Assets/`: `TilesetMonk.ico` (the program file, Windows), `TilesetMonk.png` (embedded; the window icon on every system, given to `CanvasAppOptions.Icon`) and `TilesetMonk.svg`. Change the script and run it again; do not edit the files by hand.
- **Speed** (Release, 160 x 54 cells, 32 colors, 8 tiles): about 0.1 s to convert a 2544 x 1437 picture.

## AsciiCanvas

The canvas in `src/AsciiCanvas.*` follows the rules of this repository (`AGENTS.md`, the coding kit, the safe-write test). What
the canvas needs beyond them:

- **Only for Tileset Monk**: change the canvas when Tileset Monk needs it, and note in [docs/ASCIICANVAS.md](docs/ASCIICANVAS.md) how it differs from AsciiCanvas. Keep the namespaces `AsciiCanvas` and `AsciiCanvas.Avalonia`.
- **`CellCanvas` is thread-safe** (one lock; the back buffer is published by `Present()`); `CellGrid` is not. Drawing without `Present()` is never shown. Custom glyphs, the palette and the glyph outline are published with the frame (`FrameInfo`), so a frame never disagrees with them.
- **Every `Present()` repaints the whole grid**: the cost depends on the grid size, not on how much changed. Custom glyphs and outlines are drawn as rectangles, cell by cell; plain text is drawn as glyph runs. Measure in Release before and after changing `CellRenderer`, `RenderResources` or `CanvasView.Render`.
- **Expected failures are not exceptions**: drawing outside the grid is clipped. Exceptions are for bad arguments.
- **No `Console` in the libraries**; `CancellationToken` parameters are named `cancellationToken`, and library awaits use `ConfigureAwait(false)`. `AsciiCanvas.Core` is `IsAotCompatible`.
- **Fonts**: Cascadia Mono (default) and JetBrains Mono are embedded and reached through `CanvasFonts` by family name; a wrong name crashes at the first render. Do not change the font files, and keep the OFL texts and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) with them.
- **The window runs on an STA thread on Windows** (`CanvasApp.Run`), which the clipboard needs; the Avalonia `Application` is made on that thread.
- **The `Key` enum members are not documented one by one** (CS1591 is suppressed for that enum only): the names are the keys.
- **ReSharper**: each canvas project has a `*.csproj.DotSettings` that hides the kinds of findings that come from ReSharper seeing only this solution (public API Tileset Monk does not use, record members no one reads here, default values stated on purpose, and closures in the tests). Fix anything else.

## Publishing safety

See [Publishing](AGENTS.md#publishing) in `AGENTS.md`. Not on GitHub yet; commits use the GitHub no-reply address (set in this clone's git config).

## Reference files (read on demand, not loaded at start)

- `.claude/csharp-coding-kit/reference/antipatterns.md` — BAD/GOOD catalog; use when reviewing code
- `.claude/csharp-coding-kit/reference/snippets.md` — Result, ProblemDetails mapping, exception handler, endpoint groups, test fixture
- `.claude/csharp-coding-kit/reference/architecture-advisor.md` — architecture questionnaire and decision matrix

## Corrections learned

<!-- When Claude gets something wrong and you correct it, add a one-line rule here. -->
