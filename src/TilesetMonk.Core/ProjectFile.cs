using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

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

    /// <summary>Writes a project. A source picture is stored relative to the project file when it is on the same drive.</summary>
    /// <param name="project">The project.</param>
    /// <param name="path">The file to write; it is replaced if it exists.</param>
    public static void Save(TileProject project, string path)
    {
        ArgumentNullException.ThrowIfNull(project);
        var document = project.Document;
        var folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        var rows = new List<string>(document.Rows);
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
            project.SourceImage is null ? null : Path.GetRelativePath(folder, project.SourceImage).Replace('\\', '/'),
            project.Conversion is null ? null : new ConversionDto(project.Conversion.Columns, project.Conversion.Rows, project.Conversion.PaletteSize));
        Write(path, dto, ProjectJson.Default.ProjectDto);
    }

    /// <summary>Reads a project.</summary>
    /// <param name="path">The file to read.</param>
    /// <returns>The project; <see cref="TileProject.SourceImage"/> is a full path.</returns>
    /// <exception cref="InvalidDataException">The file is not a valid project.</exception>
    public static TileProject Load(string path)
    {
        var dto = Read(path, ProjectJson.Default.ProjectDto);
        Expect(dto.Format == ProjectFormat, $"Not a Tileset Monk project (format '{dto.Format}').");
        Expect(dto.Columns is >= 1 and <= TileDocument.MaxSize && dto.Rows is >= 1 and <= TileDocument.MaxSize, "The grid size is out of range.");
        Expect(dto.Cells.Count == dto.Rows, $"Expected {dto.Rows} rows of cells, found {dto.Cells.Count}.");

        var tileset = FromDto(dto.Tileset);
        var palette = Guard(() => new Palette(dto.Palette.Select(ParseColor)));
        var cells = new TileCell[dto.Columns * dto.Rows];
        for (var row = 0; row < dto.Rows; row++)
        {
            var parts = dto.Cells[row].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Expect(parts.Length == dto.Columns, $"Row {row} has {parts.Length} cells; expected {dto.Columns}.");
            for (var column = 0; column < dto.Columns; column++)
            {
                cells[(row * dto.Columns) + column] = ParseCell(parts[column], row, column);
            }
        }

        var document = Guard(() => new TileDocument(tileset, palette, dto.Columns, dto.Rows, cells));
        var folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        var source = dto.SourceImage is null ? null : Path.GetFullPath(Path.Combine(folder, dto.SourceImage));
        var conversion = dto.Conversion is null
            ? null
            : new ConversionOptions { Columns = dto.Conversion.Columns, Rows = dto.Conversion.Rows, PaletteSize = dto.Conversion.PaletteSize };
        return new TileProject(document, source, conversion);
    }

    /// <summary>Writes a tileset on its own, to use it for other pictures.</summary>
    /// <param name="tileset">The tileset.</param>
    /// <param name="path">The file to write; it is replaced if it exists.</param>
    public static void SaveTileset(Tileset tileset, string path)
    {
        ArgumentNullException.ThrowIfNull(tileset);
        Write(path, new TilesetFileDto(TilesetFormat, ToDto(tileset)), ProjectJson.Default.TilesetFileDto);
    }

    /// <summary>Reads a tileset written by <see cref="SaveTileset"/>.</summary>
    /// <param name="path">The file to read.</param>
    /// <returns>The tileset.</returns>
    /// <exception cref="InvalidDataException">The file is not a valid tileset.</exception>
    public static Tileset LoadTileset(string path)
    {
        var dto = Read(path, ProjectJson.Default.TilesetFileDto);
        Expect(dto.Format == TilesetFormat, $"Not a Tileset Monk tileset (format '{dto.Format}').");
        return FromDto(dto.Tileset);
    }

    private static TilesetDto ToDto(Tileset tileset) =>
        new(tileset.Width, tileset.Height, [.. tileset.Tiles.Select(t => new TileDto(t.Name, [.. t.Mask.ToRows()]))]);

    private static Tileset FromDto(TilesetDto? dto)
    {
        Expect(dto is not null, "The tileset is missing.");
        return Guard(() => new Tileset(dto.Tiles.Select(t => new Tile(t.Name, TileMask.Parse([.. t.Rows])))));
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

    private static void Write<T>(string path, T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        using var file = File.Create(path);
        JsonSerializer.Serialize(file, value, type);
    }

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

internal sealed record ProjectDto(
    string Format,
    TilesetDto Tileset,
    List<string> Palette,
    int Columns,
    int Rows,
    List<string> Cells,
    string? SourceImage = null,
    ConversionDto? Conversion = null);

internal sealed record ConversionDto(int Columns, int? Rows = null, int PaletteSize = 32);

internal sealed record TilesetFileDto(string Format, TilesetDto Tileset);

internal sealed record TilesetDto(int Width, int Height, List<TileDto> Tiles);

internal sealed record TileDto(string Name, List<string> Rows);

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectRequiredConstructorParameters = true,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(ProjectDto))]
[JsonSerializable(typeof(TilesetFileDto))]
internal sealed partial class ProjectJson : JsonSerializerContext;
