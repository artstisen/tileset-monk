using System.Text.Json.Serialization;

namespace TilesetMonk;

// The JSON shape of project and tileset files, read and written by ProjectFile. The records and the source-generated context are
// one small feature (the file format), so they share this file. Items of lists are nullable: the JSON reader checks properties
// for null but not the items of a list, so ProjectFile checks them (Required). Shades are "color:source", two palette indexes each.
internal sealed record ProjectDto(
    string Format,
    TilesetDto Tileset,
    List<string?> Palette,
    int Columns,
    int Rows,
    List<string?> Cells,
    string? SourceImage = null,
    ConversionDto? Conversion = null,
    OutlineDto? Outline = null,
    double ShadeOffset = ColorMath.DefaultShadeOffset,
    PixelsDto? Pixels = null,
    FrameDto? Frame = null,
    string? Title = null,
    List<string?>? Shades = null);

// The frame that crops exports: the size in output pixels, the scale, the corner in tile pixels, and how it is drawn.
internal sealed record FrameDto(int Width, int Height, int Scale, int X, int Y, string Style = "square", string? Edge = null);

// The pixel layer: each row with pixels as "row: <first>x<count>#rrggbb ...", runs of one color.
internal sealed record PixelsDto(bool Visible, List<string?> Rows);

internal sealed record OutlineDto(bool Visible, string Color, double Width);

internal sealed record ConversionDto(int Columns, int? Rows = null, int PaletteSize = 32, bool KeepPalette = false,
    bool SampledPalette = false,
    int Dark = 0,
    int Mid = 0,
    int Bright = 0,
    int Sharpen = 0,
    int Saturation = 0,
    bool Invert = false,
    string? Mode = null,
    List<ShiftDto?>? Shifts = null,
    int Contrast = 0,
    int? TileCount = null);

// A preprocessing color change: from and to as #rrggbb.
internal sealed record ShiftDto(string From, string To, int Range);

internal sealed record TilesetFileDto(string Format, TilesetDto Tileset);

internal sealed record TilesetDto(int Width, int Height, List<TileDto?> Tiles);

internal sealed record TileDto(string Name, List<string?> Rows);

[JsonSourceGenerationOptions(
    WriteIndented = true,
    NewLine = "\n",
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectRequiredConstructorParameters = true,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(ProjectDto))]
[JsonSerializable(typeof(TilesetFileDto))]
internal sealed partial class ProjectJson : JsonSerializerContext;
