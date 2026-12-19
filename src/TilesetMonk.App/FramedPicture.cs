namespace TilesetMonk.App;

/// <summary>
/// The picture the Out tab shows: the drawing with the frame over it. Inside the frame it is as exported, with the edge color where
/// there is no drawing and any lines through the middle; outside it the drawing is dark, and a line goes around the frame. Pure math.
/// </summary>
public static class FramedPicture
{
    /// <summary>Makes the picture of <paramref name="area"/>.</summary>
    /// <param name="drawing">The pixels of the drawing, or of a part of it, as 0xRRGGBB.</param>
    /// <param name="drawingAt">Where those pixels are, in pixels of the drawing.</param>
    /// <param name="enlarge">Picture pixels for each pixel of the drawing, so the lines can be thinner than one.</param>
    /// <param name="area">The part to make, in picture pixels.</param>
    /// <param name="shrink">Takes one picture pixel of so many, across and down, for an area too large to make whole.</param>
    /// <param name="frame">The frame, in picture pixels.</param>
    /// <param name="line">The width of the lines, in picture pixels.</param>
    /// <param name="centerLines">True for see-through lines through the middle of the frame.</param>
    /// <param name="colors">The colors inside the frame without a drawing, outside both, and of the line around the frame.</param>
    /// <returns>The pixels of <paramref name="area"/>, row by row (<see cref="SizeOf"/>).</returns>
    public static uint[] Make(
        ReadOnlySpan<uint> drawing,
        (int X, int Y, int Width, int Height) drawingAt,
        int enlarge,
        (int X, int Y, int Width, int Height) area,
        int shrink,
        (int X, int Y, int Width, int Height) frame,
        int line,
        bool centerLines,
        (uint Edge, uint Outside, uint Line) colors)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(enlarge, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(shrink, 1);
        var (width, height) = SizeOf(area, shrink);
        var pixels = new uint[width * height];
        var centerX = frame.X + ((frame.Width - line) / 2);
        var centerY = frame.Y + ((frame.Height - line) / 2);
        for (var row = 0; row < height; row++)
        {
            var y = area.Y + (row * shrink);
            var drawingRow = FloorDivide(y, enlarge) - drawingAt.Y;
            var hasDrawing = drawingRow >= 0 && drawingRow < drawingAt.Height;
            var inFrameRow = y >= frame.Y && y < frame.Y + frame.Height;
            var inLineRow = y >= frame.Y - line && y < frame.Y + frame.Height + line;
            var inCenterRow = centerLines && y >= centerY && y < centerY + line;
            for (var column = 0; column < width; column++)
            {
                var x = area.X + (column * shrink);
                var drawingColumn = FloorDivide(x, enlarge) - drawingAt.X;
                uint? color = hasDrawing && drawingColumn >= 0 && drawingColumn < drawingAt.Width
                    ? drawing[(drawingRow * drawingAt.Width) + drawingColumn]
                    : null;
                uint shown;
                if (inFrameRow && x >= frame.X && x < frame.X + frame.Width)
                {
                    shown = color ?? colors.Edge;
                    if (inCenterRow || (centerLines && x >= centerX && x < centerX + line))
                    {
                        shown = Marked(shown);
                    }
                }
                else if (inLineRow && x >= frame.X - line && x < frame.X + frame.Width + line)
                {
                    shown = colors.Line;
                }
                else
                {
                    shown = color is { } drawn ? Dimmed(drawn) : colors.Outside;
                }

                pixels[(row * width) + column] = shown;
            }
        }

        return pixels;
    }

    /// <summary>The width and height of the picture <see cref="Make"/> gives for an area.</summary>
    public static (int Width, int Height) SizeOf((int X, int Y, int Width, int Height) area, int shrink) =>
        ((area.Width + shrink - 1) / shrink, (area.Height + shrink - 1) / shrink);

    // Three eighths of each channel.
    private static uint Dimmed(uint color) => ((color >> 2) & 0x3F3F3F) + ((color >> 3) & 0x1F1F1F);

    // Halfway to white on a dark color and to black on a light one, so the line shows on every color and the color shows through.
    private static uint Marked(uint color)
    {
        var light = (2 * ((color >> 16) & 0xFF)) + (4 * ((color >> 8) & 0xFF)) + (color & 0xFF);
        return ((color >> 1) & 0x7F7F7F) + (light < 7 * 128 ? 0x808080u : 0);
    }

    private static int FloorDivide(int value, int by) => (value >= 0 ? value : value - by + 1) / by;
}
