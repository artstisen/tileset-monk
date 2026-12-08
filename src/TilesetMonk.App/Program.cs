using System.Globalization;
using AsciiCanvas.Avalonia;
using TilesetMonk.App;

// Usage: TilesetMonk [project.tmonk | picture] [--font-size=N]
string? file = null;
var fontSize = 14.0;
foreach (var arg in args)
{
    if (arg.StartsWith("--font-size=", StringComparison.Ordinal)
        && double.TryParse(arg["--font-size=".Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out var size)
        && size is >= ZoomSteps.Smallest and <= ZoomSteps.Largest)
    {
        fontSize = size;
    }
    else if (!arg.StartsWith("--", StringComparison.Ordinal))
    {
        file = arg;
    }
}

return CanvasApp.Run(
    canvas => new MonkApp(canvas, file).RunAsync(canvas.Closed),
    new CanvasAppOptions
    {
        Title = "Tileset Monk",
        Columns = 150,
        Rows = 48,
        FontSize = fontSize,
        Sizing = CanvasSizing.FillWithCells,
        Icon = WindowIcon(),
    });

// The monk drawn by tools/icon.py, built into the program.
static byte[] WindowIcon()
{
    using var stream = typeof(MonkApp).Assembly.GetManifestResourceStream("TilesetMonk.png")
        ?? throw new InvalidOperationException("The window icon TilesetMonk.png is missing from the program.");
    using var bytes = new MemoryStream();
    stream.CopyTo(bytes);
    return bytes.ToArray();
}
