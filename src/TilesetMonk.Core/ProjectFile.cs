using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace TilesetMonk;

/// <summary>
/// Reads and writes projects (<c>.tmonk</c>) and tilesets (<c>.tiles</c>) as JSON. Tiles are stored as text rows (<c>#.#</c>) and
/// cells as one string per row (<c>tile:fg:bg</c> separated by spaces), so both files can be read and diffed by people.
/// </summary>
public static class ProjectFile
{
    /// <summary>The format name written into project files.</summary>
    public const string ProjectFormat = "tileset-monk/project/1";

    /// <summary>The format name written into tileset files.</summary>
    public const string TilesetFormat = "tileset-monk/tileset/1";

    /// <summary>The most colored pixels a project's pixel layer may have, so a small forged file cannot use up the memory.</summary>
    public const long MaxLayerPixels = 100_000_000;

    /// <summary>Writes a project. A source picture is stored relative to the project file when it is on the same drive.</summary>
    /// <param name="project">The project.</param>
    /// <param name="path">The file to write; it is replaced if it exists.</param>
    public static void Save(TileProject project, string path)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentException.ThrowIfNullOrEmpty(path);
        var document = project.Document;
        var folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        var rows = new List<string?>(document.Rows);
        var text = new StringBuilder();
        for (var row = 0; row < document.Rows; row++)
        {
            text.Clear();
            for (var column = 0; column < document.Columns; column++)
            {
                var cell = document[column, row];
                if (column > 0)
                {
                    text.Append(' ');
                }

                text.Append(CultureInfo.InvariantCulture, $"{cell.Tile}:{cell.Foreground}:{cell.Background}");
            }

            rows.Add(text.ToString());
        }

        var dto = new ProjectDto(
            ProjectFormat,
            ToDto(document.Tileset),
            [.. document.Palette.Colors.Select(ColorMath.ToHex)],
            document.Columns,
            document.Rows,
            rows,
            project.SourceImage is null ? null : PortablePath(Path.GetRelativePath(folder, project.SourceImage)),
            project.Conversion is not { } c
                ? null
                : new ConversionDto(
                    c.Columns,
                    c.Rows,
                    c.PaletteSize,
                    c.KeepPalette,
                    c.SampledPalette,
                    c.Preprocessing.Dark,
                    c.Preprocessing.Mid,
                    c.Preprocessing.Bright,
                    c.Preprocessing.Sharpen,
                    c.Preprocessing.Saturation,
                    c.Preprocessing.Invert,
                    ModeName(c.Preprocessing.Mode),
                    c.Preprocessing.Shifts.IsEmpty
                        ? null
                        : [.. c.Preprocessing.Shifts.Select(shift => new ShiftDto(ColorMath.ToHex(shift.From), ColorMath.ToHex(shift.To), shift.Range))],
                    c.Preprocessing.Contrast,
                    c.TileCount),
            new OutlineDto(document.Outline.Visible, ColorMath.ToHex(document.Outline.Color), document.Outline.Width),
            project.ShadeOffset,
            ToDto(document),
            project.Frame is not { } frame
                ? null
                : new FrameDto(
                    frame.Width,
                    frame.Height,
                    frame.Scale,
                    frame.X,
                    frame.Y,
                    frame.Style.ToString().ToLowerInvariant(),
                    frame.EdgeColor is { } edge ? ColorMath.ToHex(edge) : null),
            project.Title,
            project.Shades is { } shades
                ? [.. shades.OrderBy(shade => shade.Key).Select(shade => string.Create(CultureInfo.InvariantCulture, $"{shade.Key}:{shade.Value}"))]
                : null);
        Write(path, dto, ProjectJson.Default.ProjectDto);
    }

    /// <summary>Reads a project.</summary>
    /// <param name="path">The file to read.</param>
    /// <returns>The project; <see cref="TileProject.SourceImage"/> is a full path.</returns>
    /// <exception cref="InvalidDataException">The file is not a valid project.</exception>
    public static TileProject Load(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var dto = Read(path, ProjectJson.Default.ProjectDto);
        Expect(dto.Format == ProjectFormat, $"Not a Tileset Monk project (format '{dto.Format}').");
        Expect(dto.Columns is >= 1 and <= TileDocument.MaxSize && dto.Rows is >= 1 and <= TileDocument.MaxSize, "The grid size is out of range.");
        Expect(dto.Cells.Count == dto.Rows, $"Expected {dto.Rows} rows of cells, found {dto.Cells.Count}.");
        Expect(dto.ShadeOffset is >= ColorMath.MinShadeOffset and <= ColorMath.MaxShadeOffset, "The shade offset is out of range.");
        Expect(dto.Title is null || ExportMetadata.IsValid(dto.Title), $"The title is not one line of at most {ExportMetadata.MaxLength} characters.");
        var cellRows = Required(dto.Cells, "A row of cells is missing.");
        var colors = Required(dto.Palette, "A palette color is missing.");

        var tileset = FromDto(dto.Tileset);
        var palette = Guard(() => new Palette(colors.Select(ParseColor)));
        var cells = new TileCell[dto.Columns * dto.Rows];
        for (var row = 0; row < dto.Rows; row++)
        {
            var parts = cellRows[row].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Expect(parts.Length == dto.Columns, $"Row {row} has {parts.Length} cells; expected {dto.Columns}.");
            for (var column = 0; column < dto.Columns; column++)
            {
                cells[(row * dto.Columns) + column] = ParseCell(parts[column], row, column);
            }
        }

        var document = Guard(() => new TileDocument(tileset, palette, dto.Columns, dto.Rows, cells));
        if (dto.Outline is { } outline)
        {
            document.Outline = Guard(() => new TileOutline { Visible = outline.Visible, Color = ParseColor(outline.Color), Width = outline.Width });
        }

        if (dto.Pixels is { } pixels)
        {
            document.Pixels = PixelLayer.FromRuns(
                document.Columns, document.Rows, tileset.Width, tileset.Height, ParsePixels(Required(pixels.Rows, "A row of pixels is missing."), document.Pixels));
            document.PixelsVisible = pixels.Visible;
        }

        var folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        var source = dto.SourceImage is { } image ? Guard(() => Path.GetFullPath(Path.Combine(folder, image))) : null;
        var conversion = dto.Conversion is null
            ? null
            : ConversionOf(dto.Conversion);
        return new TileProject(document, source, conversion, dto.ShadeOffset, dto.Frame is null ? null : FrameOf(dto.Frame), dto.Title, ShadesOf(dto.Shades, palette.Count));
    }

    private static Dictionary<int, int>? ShadesOf(List<string?>? items, int colors)
    {
        if (items is null)
        {
            return null;
        }

        var shades = new Dictionary<int, int>();
        foreach (var item in Required(items, "A shade is missing."))
        {
            var parts = item.Split(':');
            if (parts.Length != 2 || !TryParseCount(parts[0], out var color) || !TryParseCount(parts[1], out var made)
                || color >= colors || made >= colors || !shades.TryAdd(color, made))
            {
                throw new InvalidDataException($"'{Start(item)}' is not a shade; expected <palette color>:<the color it is made from>, each once.");
            }
        }

        // A shade of a shade is taken for an ordinary color: no reason to refuse the whole drawing.
        return shades.Where(shade => !shades.ContainsKey(shade.Value)).ToDictionary();
    }

    private static ExportFrame FrameOf(FrameDto dto)
    {
        Expect(Enum.TryParse<PixelStyle>(dto.Style, ignoreCase: true, out var style), $"'{dto.Style}' is not a style; expected square, gap or rounded.");
        var frame = new ExportFrame(dto.Width, dto.Height, dto.Scale, dto.X, dto.Y)
        {
            Style = style,
            EdgeColor = dto.Edge is null ? null : ParseColor(dto.Edge),
        };
        Expect(frame.IsValid, "The export frame is out of range.");
        return frame;
    }

    private static ConversionOptions ConversionOf(ConversionDto conversion)
    {
        Expect(
            conversion.Columns is >= 1 and <= TileDocument.MaxSize && conversion.Rows is null or (>= 1 and <= TileDocument.MaxSize),
            "The conversion grid size is out of range.");
        Expect(conversion.PaletteSize is >= 1 and <= Palette.MaxColors, "The conversion palette size is out of range.");
        Expect(conversion.TileCount is null or (>= 1 and <= Tileset.MaxTiles), "The conversion tile count is out of range.");
        return new ConversionOptions
        {
            Columns = conversion.Columns,
            Rows = conversion.Rows,
            PaletteSize = conversion.PaletteSize,
            KeepPalette = conversion.KeepPalette,
            SampledPalette = conversion.SampledPalette,
            Preprocessing = PreprocessingOf(conversion),
            TileCount = conversion.TileCount,
        };
    }

    private static Preprocessing PreprocessingOf(ConversionDto conversion)
    {
        var mode = conversion.Mode switch
        {
            null or "color" => ColorMode.Color,
            "gray" => ColorMode.Gray,
            "bw" => ColorMode.BlackWhite,
            var other => throw new InvalidDataException($"'{other}' is not a preprocessing mode; expected color, gray or bw."),
        };
        var settings = new Preprocessing(
            conversion.Dark,
            conversion.Mid,
            conversion.Bright,
            conversion.Sharpen,
            conversion.Saturation,
            conversion.Invert,
            mode,
            conversion.Contrast)
        {
            Shifts = [.. Required(conversion.Shifts ?? [], "A color change is missing.").Select(shift => new ColorShift(ParseColor(shift.From), ParseColor(shift.To), shift.Range))],
        };
        return settings.IsValid
            ? settings
            : throw new InvalidDataException($"The preprocessing settings are out of range. {Preprocessing.Limits}");
    }

    private static string? ModeName(ColorMode mode) => mode switch
    {
        ColorMode.Gray => "gray",
        ColorMode.BlackWhite => "bw",
        _ => null,
    };

    /// <summary>Writes a tileset on its own, to use it for other pictures.</summary>
    /// <param name="tileset">The tileset.</param>
    /// <param name="path">The file to write; it is replaced if it exists.</param>
    public static void SaveTileset(Tileset tileset, string path)
    {
        ArgumentNullException.ThrowIfNull(tileset);
        ArgumentException.ThrowIfNullOrEmpty(path);
        Write(path, new TilesetFileDto(TilesetFormat, ToDto(tileset)), ProjectJson.Default.TilesetFileDto);
    }

    /// <summary>Reads a tileset written by <see cref="SaveTileset"/>.</summary>
    /// <param name="path">The file to read.</param>
    /// <returns>The tileset.</returns>
    /// <exception cref="InvalidDataException">The file is not a valid tileset.</exception>
    public static Tileset LoadTileset(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var dto = Read(path, ProjectJson.Default.TilesetFileDto);
        Expect(dto.Format == TilesetFormat, $"Not a Tileset Monk tileset (format '{dto.Format}').");
        return FromDto(dto.Tileset);
    }

    // Null for an empty layer that shows, as every drawing has at first. What could not be opened again is not saved.
    private static PixelsDto? ToDto(TileDocument document)
    {
        if (document.Pixels.IsEmpty && document.PixelsVisible)
        {
            return null;
        }

        if (document.Pixels.Runs().Sum(run => (long)run.Length) > MaxLayerPixels)
        {
            throw new InvalidOperationException($"The drawing has more than {MaxLayerPixels / 1_000_000} million pixels over the tiles, too many to save.");
        }

        return new PixelsDto(
            document.PixelsVisible,
            [.. document.Pixels.Runs()
                .GroupBy(run => run.Y)
                .Select(row => string.Create(
                    CultureInfo.InvariantCulture,
                    $"{row.Key}: {string.Join(' ', row.Select(run => string.Create(CultureInfo.InvariantCulture, $"{run.X}x{run.Length}{ColorMath.ToHex(run.Color)}")))}"))]);
    }

    // Rows and runs come in order and never overlap, as they are written, so a small file cannot ask for endless work.
    private static IEnumerable<PixelRun> ParsePixels(List<string> rows, PixelLayer layer)
    {
        var last = -1;
        long total = 0;
        foreach (var row in rows)
        {
            var parts = row.Split(':');
            if (parts.Length != 2 || !TryParseCount(parts[0], out var y) || y >= layer.Height || y <= last)
            {
                throw new InvalidDataException($"'{Start(row)}' is not a row of pixels; expected 'row: <first>x<count>#rrggbb ...' within the drawing, in order.");
            }

            last = y;
            foreach (var run in ParseRuns(parts[1], y, layer.Width))
            {
                total += run.Length;
                Expect(total <= MaxLayerPixels, $"The drawing has more than {MaxLayerPixels / 1_000_000} million pixels over the tiles.");
                yield return run;
            }
        }
    }

    private static IEnumerable<PixelRun> ParseRuns(string text, int y, int width)
    {
        var next = 0;
        foreach (var run in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var times = run.IndexOf('x', StringComparison.Ordinal);
            var hash = run.IndexOf('#', StringComparison.Ordinal);
            if (times < 1 || hash < times
                || !TryParseCount(run[..times], out var x)
                || !TryParseCount(run[(times + 1)..hash], out var length)
                || length < 1 || x < next || x >= width || length > width - x)
            {
                throw new InvalidDataException($"'{Start(run)}' is not a run of pixels in row {y}; expected <first>x<count>#rrggbb within the drawing, in order.");
            }

            next = x + length;
            yield return new PixelRun(x, y, length, ParseColor(run[hash..]));
        }
    }

    // Enough of a text from a file for a message.
    private static string Start(string text) => text.Length <= 60 ? text : text[..60] + "...";

    private static bool TryParseCount(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);

    private static TilesetDto ToDto(Tileset tileset) =>
        new(tileset.Width, tileset.Height, [.. tileset.Tiles.Select(t => new TileDto(t.Name, [.. t.Mask.ToRows()]))]);

    private static Tileset FromDto(TilesetDto? dto)
    {
        Expect(dto is not null, "The tileset is missing.");
        var tiles = Required(dto.Tiles, "A tile is missing.")
            .Select(tile => new Tile(tile.Name, Guard(() => TileMask.Parse([.. Required(tile.Rows, $"A row of tile '{tile.Name}' is missing.")]))))
            .ToList();
        return Guard(() => new Tileset(tiles));
    }

    // Forward slashes work on every system; on Linux a backslash is part of a file name and stays.
    private static string PortablePath(string path) => OperatingSystem.IsWindows() ? path.Replace('\\', '/') : path;

    // The items of a list read from a file, which must all be there (a null item makes the file invalid).
    private static List<T> Required<T>(List<T?> items, string message)
        where T : class
    {
        var present = items.OfType<T>().ToList();
        Expect(present.Count == items.Count, message);
        return present;
    }

    private static TileCell ParseCell(string text, int row, int column)
    {
        var parts = text.Split(':');
        if (parts.Length == 3
            && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var tile)
            && byte.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var fg)
            && byte.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var bg))
        {
            return new TileCell(tile, fg, bg);
        }

        throw new InvalidDataException($"Cell {column},{row} is '{text}'; expected tile:foreground:background.");
    }

    private static uint ParseColor(string text) =>
        ColorMath.TryParseHex(text, out var color) ? color : throw new InvalidDataException($"'{text}' is not a #rrggbb color.");

    private static void Write<T>(string path, T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type) =>
        SafeFile.Write(path, stream => JsonSerializer.Serialize(stream, value, type));

    private static T Read<T>(string path, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        using var file = File.OpenRead(path);
        try
        {
            return JsonSerializer.Deserialize(file, type) ?? throw new InvalidDataException("The file is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"The file is not valid JSON for Tileset Monk: {ex.Message}", ex);
        }
    }

    // Model constructors throw ArgumentException for bad values; from a file, those are bad data.
    private static T Guard<T>(Func<T> create)
    {
        try
        {
            return create();
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
    }

    private static void Expect([DoesNotReturnIf(false)] bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidDataException(message);
        }
    }
}
