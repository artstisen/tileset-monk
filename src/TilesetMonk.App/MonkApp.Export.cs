namespace TilesetMonk.App;

// The export command.
public sealed partial class MonkApp
{
    private void Export(ParsedCommand parsed)
    {
        // The file name runs up to the first name=value setting, so it may contain spaces.
        var settingsFrom = parsed.FirstSetting(1);
        var path = PathArgument(parsed, 0, settingsFrom, "export <file.svg|file.png> [style=...] [scale=N] [size=WxH] [at=X,Y] [edge=#rrggbb] [gap=F] [grout=#rrggbb]");
        var options = new ExportOptions { Metadata = Metadata() };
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
                "size" => options with { Size = ParsedCommand.ParseSize(value) },
                "at" => options with { Corner = ParsedCommand.ParseCorner(value) },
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
        if (options.Size is var (width, height) && scaled && options.Corner is null)
        {
            var frame = new ExportFrame(width, height, options.PixelSize, 0, 0).CenteredOn(_session.Document);
            options = options with { Corner = (frame.X, frame.Y) };
        }

        ExportTo(path, options);
    }

    private static PixelStyle StyleArgument(string text) =>
        Enum.TryParse<PixelStyle>(text, ignoreCase: true, out var style) && Enum.IsDefined(style)
            ? style
            : throw new FormatException($"Unknown style '{text}'; use square, gap or rounded.");

    private void ExportTo(string path, ExportOptions options)
    {
        Action<TileDocument, string, ExportOptions> save = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".svg" => SvgExporter.Save,
            ".png" => PngExporter.Save,
            _ => throw new FormatException("Export to a .svg or .png file."),
        };
        WriteFile(path, () =>
        {
            save(_session.Document, path, options);
            ForgetOtherDrawings();
            _written.Add(path);
            Say($"Exported {path}");
        }, IsWritten(path));
    }

    private static double Fraction(string text) =>
        ParsedCommand.TryParseDecimal(text, out var value) && value is >= 0 and <= 0.5
            ? value
            : throw new FormatException($"'{text}' should be a number from 0 to 0.5.");
}
